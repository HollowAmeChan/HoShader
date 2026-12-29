"""Private Unity cache for ho_motion. No HTTP listener, Editor window, or installed service."""
import contextlib
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import time
import uuid

HERE = Path(__file__).resolve().parent
CORE = ("Plan", "Controls", "Curves", "Edit", "Batch", "Take", "Rig", "ContactClip", "Avatar")
MARKER = "HOLIVE_MOTION_V1"
HIDDEN = getattr(subprocess, "CREATE_NO_WINDOW", 0)


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def atomic(path, data):
    tmp = path.with_name(path.name + "." + uuid.uuid4().hex + ".part")
    try:
        tmp.write_bytes(data)
        os.replace(tmp, path)
    finally:
        tmp.unlink(missing_ok=True)


def pack(data):
    return json.dumps(data, ensure_ascii=False, allow_nan=False, indent=2).encode("utf-8")


def load(path):
    return path.read_text(encoding="utf-8-sig")


def local_path(path):
    return Path(path).expanduser().resolve()


def settings(config=None):
    config = config or os.getenv("HOLIVE_MOTION_CONFIG")
    data = {}
    if config:
        config = local_path(config)
        data = json.loads(load(config))
        for key in ("unity", "engine", "cache", "ajian", "blender", "dynamics", "flowhmr", "flowhmr_python"):
            if data.get(key):
                data[key] = str((config.parent / Path(data[key]).expanduser()).resolve())
    for key in ("unity", "engine", "cache", "ajian", "blender", "dynamics", "flowhmr", "flowhmr_python", "version", "idle", "timeout"):
        if os.getenv("HOLIVE_MOTION_" + key.upper()):
            data[key] = os.environ["HOLIVE_MOTION_" + key.upper()]
    bundled = HERE.parent / "references/engine"
    if "engine" not in data:
        repo = next((parent / "HoLive/Editor/Motion" for parent in HERE.parents
                     if (parent / "HoLive/Editor/Motion/HoMotionEdit.cs").is_file()), None)
        data["engine"] = str(bundled if bundled.is_dir() else repo or HERE / "engine")
    data.setdefault("cache", str(Path.cwd() / "work/HoLiveMotionHost"))
    if not data.get("unity") and os.name == "nt":
        base = Path(os.getenv("ProgramFiles", "C:/Program Files")) / "Unity/Hub/Editor"
        editors = [p for p in base.glob("6000.*/Editor/Unity.exe") if p.is_file()]
        if editors:
            data["unity"] = str(max(editors, key=lambda p: [int(x) for x in re.findall(r"\d+", p.parents[1].name)]))
    return data


@contextlib.contextmanager
def exclusive(path, timeout):
    """Serialize local sessions. OS locks are released even after an interrupted client."""
    if os.name == "nt":
        import msvcrt
    else:
        import fcntl
    end = time.monotonic() + timeout
    with path.open("a+b") as f:
        if f.seek(0, 2) == 0:
            f.write(b"0")
            f.flush()
        while True:
            f.seek(0)
            try:
                if os.name == "nt":
                    msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
                else:
                    fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
                break
            except OSError:
                if time.monotonic() >= end:
                    raise TimeoutError("Another motion job is still using the cache")
                time.sleep(.1)
        try:
            yield
        finally:
            if os.name == "nt":
                f.seek(0)
                msvcrt.locking(f.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(f, fcntl.LOCK_UN)


class Host:
    def __init__(self, config):
        self.config = config
        self.path = local_path(config["cache"])
        self.timeout = float(config.get("timeout", 240))
        self.engine = local_path(config["engine"])
        self.exchange = self.path / "Exchange"
        self.ready = self.exchange / "ready"
        self.lock = self.path / "Temp/UnityLockfile"
        self.log = self.path / "worker.log"
        self.inputs = self.path / "Assets/Inputs"
        self.pid = self.exchange / "pid"
        self.process = None
        self.cold = False
        self.fingerprints = {}
        self.in_session = False

    @contextlib.contextmanager
    def session(self):
        if self.in_session:
            yield self
            return
        self.path.mkdir(parents=True, exist_ok=True)
        tag = self.path / ".holive-motion-host"
        if not tag.exists() and any(p.name != ".motion.lock" for p in self.path.iterdir()):
            raise ValueError("Cache must be a NEW directory, never an existing Unity project")
        with exclusive(self.path / ".motion.lock", self.timeout):
            if not tag.exists():
                if any(p.name != ".motion.lock" for p in self.path.iterdir()):
                    raise ValueError("Cache must be a NEW directory, never an existing Unity project")
                atomic(tag, MARKER.encode())
            if load(tag).strip() != MARKER:
                raise ValueError("Not a HoLive motion cache")
            self.exchange.mkdir(exist_ok=True)
            self.in_session = True
            try:
                yield self
            finally:
                self.in_session = False

    def alive(self):
        return self.ready.exists() and self.lock.exists() and self.pid.exists()

    def stop(self):
        if self.lock.exists():
            if not self.pid.exists():
                raise RuntimeError("Cache is locked by a different editor")
            atomic(self.exchange / "stop", b"1")
            end = time.monotonic() + self.timeout
            while self.lock.exists():
                if time.monotonic() >= end:
                    raise TimeoutError("Waiting for the private editor to release its cache")
                time.sleep(.08)
        # Unity releases Temp/UnityLockfile before shutting down its package manager.
        # Reap a worker started here before allowing its scratch project to go away.
        if self.process is not None:
            try:
                self.process.wait(timeout=self.timeout)
            except subprocess.TimeoutExpired as ex:
                raise TimeoutError("Private editor is still closing") from ex
            self.process = None
        for s in ["pid", "ready", "stop", "request.json", "reply.json", "reply.json.next"]:
            (self.exchange / s).unlink(missing_ok=True)

    def prepare(self):
        unity = local_path(self.config.get("unity", ""))
        if not unity.is_file():
            raise FileNotFoundError("Configure HOLIVE_MOTION_UNITY with the Unity 6 Editor executable")
        version = self.config.get("version") or next((s for s in unity.parts if re.fullmatch(r"6000\.\d+\.\d+[abfp]\d+\w*", s)), None)
        if not version:
            raise ValueError("Set HOLIVE_MOTION_VERSION, e.g. 6000.3.15f1")
        files = {f"Assets/Editor/HoMotion{k}.cs": (self.engine / f"HoMotion{k}.cs").read_bytes() for k in CORE}
        files["Assets/Editor/HoMotionWorker.cs"] = (HERE / "HoMotionWorker.cs").read_bytes()
        files["Packages/manifest.json"] = pack({"dependencies": {"com.unity.modules.animation": "1.0.0"}})
        fingerprint = hashlib.sha256(str(unity).encode() + version.encode() + b"".join(files.values())).hexdigest()
        stamp = self.path / ".build"
        # Only our known sources can enter the scratch editor.
        for parent in (self.path / "Assets", self.path / "Packages"):
            if parent.exists():
                for item in parent.rglob("*.cs"):
                    if item.relative_to(self.path).as_posix() not in files:
                        raise ValueError(f"Unexpected C# source in private host: {item}")
        if self.alive() and stamp.exists() and load(stamp) == fingerprint:
            if time.time() - self.ready.stat().st_mtime < 4:
                return
        self.stop()
        for name, data in files.items():
            path = self.path / name
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or path.read_bytes() != data:
                atomic(path, data)
        project = self.path / "ProjectSettings/ProjectVersion.txt"
        if not project.exists() or version not in load(project):
            project.parent.mkdir(exist_ok=True)
            atomic(project, ("m_EditorVersion: " + version + "\n").encode())
        self.inputs.mkdir(parents=True, exist_ok=True)
        atomic(stamp, fingerprint.encode())
        session = uuid.uuid4().hex
        cmd = [str(unity), "-batchmode", "-nographics", "-disableManagedDebugger", "-projectPath", str(self.path),
               "-executeMethod", "HoLive.Offline.HoMotionWorker.Run", "-logFile", str(self.log), "-hoSession", session,
               "-hoIdle", str(int(self.config.get("idle", 120)))]
        # Child processes (including Unity's licensing client) can outlive the Editor.
        # Inherit the caller's directory, never pin the transient cache as their working directory.
        self.process = subprocess.Popen(cmd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                        stderr=subprocess.DEVNULL, creationflags=HIDDEN)
        atomic(self.pid, str(self.process.pid).encode())
        self.cold = True
        end = time.monotonic() + self.timeout
        while True:
            if self.process.poll() is not None:
                raise RuntimeError(f"Private editor exited ({self.process.returncode}). See {self.log}")
            try:
                if self.ready.is_file() and load(self.ready) == session:
                    return
            except OSError:
                pass
            if time.monotonic() >= end:
                atomic(self.exchange / "stop", b"1")
                raise TimeoutError(f"Private editor startup timed out. See {self.log}")
            time.sleep(.06)

    def stage(self, path, rig):
        source = local_path(path)
        ext = source.suffix.lower()
        if rig == "profile":
            if ext != ".horig" or not source.is_file() or source.stat().st_size > 64*1024*1024:
                raise ValueError("Expected a local .horig file")
        elif not source.is_file() or ext not in (".fbx", ".anim"):
            raise ValueError(f"Expected .anim or .fbx input: {source}")
        stat = source.stat()
        key = (source, stat.st_size, stat.st_mtime_ns)
        if key not in self.fingerprints:
            # Isolated imports cannot resolve references to user assets in another project.
            if ext == ".anim":
                sha = hashlib.sha256()
                with source.open("rb") as stream:
                    if not stream.read(64).lstrip(b"\xef\xbb\xbf").startswith(b"%YAML"):
                        raise ValueError("Use HoMotionBatch in the source project for binary .anim assets")
                    stream.seek(0)
                    tail = b""
                    for chunk in iter(lambda: stream.read(1 << 20), b""):
                        sha.update(chunk)
                        block = tail + chunk
                        if b"guid:" in block and re.search(rb"\bguid:\s*[a-fA-F0-9]{32}", block):
                            raise ValueError("Use HoMotionBatch in the source project for referenced .anim assets")
                        tail = block[-80:]
                self.fingerprints[key] = sha.hexdigest()
            else:
                self.fingerprints[key] = digest(source)
        sha = self.fingerprints[key]
        staged = (self.exchange if rig=="profile" else self.inputs) / (sha + "_" + rig + ext)
        if not staged.exists():
            temp = self.exchange / (uuid.uuid4().hex + ".part")
            try:
                shutil.copyfile(source, temp)
                if digest(temp) != sha:
                    raise ValueError("Source changed during import")
                os.replace(temp, staged)
            finally:
                temp.unlink(missing_ok=True)
        return staged.relative_to(self.path).as_posix(), sha

    def call(self, job):
        self.prepare()
        request = self.exchange / "request.json"
        reply = self.exchange / "reply.json"
        if request.exists() or reply.exists():
            self.stop()
            self.prepare()
        atomic(request, pack(job))
        end = time.monotonic() + self.timeout
        while not reply.exists():
            if not self.ready.exists() or not self.lock.exists():
                raise RuntimeError(f"Private editor stopped unexpectedly. See {self.log}")
            if time.monotonic() >= end:
                atomic(self.exchange / "stop", b"1")
                raise TimeoutError(f"Private editor did not finish. See {self.log}")
            time.sleep(.024)
        report = json.loads(load(reply))
        reply.unlink()
        if report.get("id") != job["id"] or report.get("error"):
            raise ValueError(report.get("error") or "Job id mismatch")
        return report
