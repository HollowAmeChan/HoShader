#!/usr/bin/env python3
"""Launch one pinned Unity Editor batch hidden and wait for its real process.

Candidate only. This module has no desktop/input automation and does not attach
to a game. The normal default is a real launch; the CPU test injects all process
operations and never starts Unity.
"""
from __future__ import annotations

import argparse
import csv
import datetime as dt
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import uuid

SCHEMA = "endfield-native-preview-hidden-unity-execution-v2"


def utc_now():
    return dt.datetime.now(dt.timezone.utc).isoformat()


def need(value, message):
    if not value:
        raise ValueError(message)


def file_pin(path):
    path = Path(path).resolve()
    data = path.read_bytes()
    return {"path": str(path), "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest().upper()}


def same_path(a, b):
    return os.path.normcase(str(Path(a).resolve())) == os.path.normcase(str(Path(b).resolve()))


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def validate_pin(identity):
    need(isinstance(identity, dict) and isinstance(identity.get("path"), str), "A complete source FileId is required.")
    actual = file_pin(identity["path"])
    need(actual["bytes"] == identity["bytes"] and actual["sha256"] == identity["sha256"], "Pinned input changed: " + identity["path"])
    return actual


def outside_assets(path, assets, label):
    path, assets = Path(path).resolve(), Path(assets).resolve()
    need(path != assets and not path.is_relative_to(assets), label + " must remain outside Assets.")
    return path


def build_plan(args, reserved_receipt=None):
    project = Path(args.project).resolve()
    editor = Path(args.unity_editor).resolve()
    log = Path(args.log).resolve()
    receipt_path = Path(args.execution_receipt or (str(log) + ".execution.json")).resolve()
    launch_path = Path(args.launch).resolve() if args.launch else project / ".nativepreview/launch.json"
    need(project.is_dir() and (project / "Assets").is_dir() and (project / "Packages/manifest.json").is_file(), "An installed isolated Unity project is required.")
    need(editor.is_file() and editor.name.lower() == "unity.exe", "Pass the actual Unity.exe path explicitly.")
    outside_assets(log, project / "Assets", "Unity log")
    outside_assets(receipt_path, project / "Assets", "Execution receipt")
    receipt_is_owned = reserved_receipt is not None and same_path(receipt_path, reserved_receipt)
    need(log != receipt_path and not log.exists() and (not receipt_path.exists() or receipt_is_owned), "Fresh distinct Unity log and execution receipt paths are required.")
    need(launch_path.is_file() and launch_path.is_relative_to(project / ".nativepreview"), "Use the installed project's pinned launch file.")
    launch = read_json(launch_path)
    need(launch.get("schema") == "endfield-native-preview-local-launch-v1" and launch.get("editorPreviewOnly") is True and launch.get("playerSupported") is False, "Explicit Editor-only installed preview launch required.")
    config = Path(launch["configurationPath"]).resolve()
    need(config.is_relative_to(project / ".nativepreview/Inputs"), "Configuration must be the installed project's generated current input.")
    config_pin = file_pin(config)
    need(config_pin["sha256"] == launch["configurationSha256"], "Installed launch/config hash mismatch.")
    source = validate_pin(launch["sourceClosureManifest"])
    dataset = validate_pin(launch["datasetManifest"])
    c = read_json(config)
    need(c.get("schema") == "endfield-natural-continuous-native-configured-dof-preview-config-v2c" and same_path(c["project"], project), "Current configuration belongs to another project/schema.")
    need(c["sourceClosureManifest"] == launch["sourceClosureManifest"] and c["datasetManifest"] == launch["datasetManifest"], "Current source/dataset identity must match the installed launch.")
    output = outside_assets(c["evidenceRootDirectory"], project / "Assets", "Evidence output")
    need(not output.exists(), "The configured evidence root must be fresh.")
    scene_relative = Path(c["outputScene"])
    need(not scene_relative.is_absolute() and scene_relative.parts[0].lower() == "assets" and ".." not in scene_relative.parts, "A safe new scene path within this project Assets is required.")
    scene = (project / scene_relative).resolve()
    need(scene.is_relative_to(project / "Assets") and not scene.exists() and not scene.parent.exists(), "A fresh configured scene folder is required.")
    need(args.action in ("RunBatch", "BuildSceneOnly"), "Only explicit native batch/build entries may be launched.")
    method = "HoShader.ZMDURP.NativePreview.Editor.EndfieldNativePreviewEntry." + args.action
    command = [str(editor), "-batchmode", "-force-d3d11", "-projectPath", str(project), "-executeMethod", method, "-endfieldContinuousPreviewConfig", str(config), "-endfieldContinuousPreviewConfigSha", config_pin["sha256"], "-logFile", str(log)]
    need("-quit" not in command and "-nographics" not in command, "The asynchronous native batch owns exit and requires its GPU.")
    return {"project": str(project), "editor": str(editor), "log": str(log), "executionReceipt": str(receipt_path), "evidenceRoot": str(output), "outputScene": str(scene), "launch": file_pin(launch_path), "configuration": config_pin, "sourceClosureManifest": source, "datasetManifest": dataset, "method": method, "arguments": command}


class SerialLease:
    """A shared exclusive-create lease, retained if the owning process is lost.

    We never delete a foreign/stale lock automatically: external Unity or a
    crashed prior launcher must first be accounted for by the serialized owner.
    The separate all-Unity process check also covers launches using other tools.
    """
    def __init__(self, path, owner):
        self.path = Path(path).resolve()
        self.owner = owner
        self.token = uuid.uuid4().hex
        self.acquired = False

    def acquire(self):
        self.path.parent.mkdir(parents=True, exist_ok=True)
        content = dict(self.owner, ownerPid=os.getpid(), leaseToken=self.token, acquiredUtc=utc_now())
        with self.path.open("x", encoding="utf-8") as stream:
            json.dump(content, stream, indent=2)
            stream.write("\n")
        self.acquired = True

    def release(self):
        if not self.acquired:
            return
        content = read_json(self.path)
        need(content.get("leaseToken") == self.token, "Serial lease identity changed; retain it for owner investigation.")
        self.path.unlink()
        self.acquired = False


def all_unity_processes(run_command):
    result = run_command(["tasklist", "/FI", "IMAGENAME eq Unity.exe", "/FO", "CSV", "/NH"], stdin=subprocess.DEVNULL, capture_output=True, check=False, creationflags=subprocess.CREATE_NO_WINDOW)
    need(result.returncode == 0, "Could not prove that no other Unity editor is running.")
    listing = result.stdout.decode(errors="replace") if isinstance(result.stdout, bytes) else result.stdout
    rows = []
    for row in csv.reader(io.StringIO(listing)):
        if row and row[0].strip().casefold() == "unity.exe":
            rows.append({"image": row[0], "pid": row[1] if len(row) > 1 else None})
    return rows


def run(args, run_command=subprocess.run, popen=subprocess.Popen):
    """Injected process functions exist only for no-launch CPU verification."""
    receipt = {"schema": SCHEMA, "phase": "preflight", "startedUtc": utc_now(), "completedUtc": None, "passed": False, "unityStarted": False, "unityPid": None, "unityExitCode": None, "exitCode": 2, "exception": None, "desktopOrInputControlled": False, "hiddenWindowRequested": True, "waitedForActualEditorProcess": False, "staleLogReused": False}
    receipt_path = Path(args.execution_receipt or (str(Path(args.log).resolve()) + ".execution.json")).resolve()
    receipt["executionReceipt"] = str(receipt_path)
    stream, lease, process = None, None, None
    leave_lease = False
    try:
        need(os.name == "nt", "This explicit hidden Unity runner supports Windows only.")
        # Reserve a fresh receipt before guards/launch so rejected or failed
        # attempts remain reviewable; no existing execution evidence is replaced.
        project = Path(args.project).resolve()
        outside_assets(receipt_path, project / "Assets", "Execution receipt")
        need(not receipt_path.exists(), "An execution receipt already exists; use a new log/receipt path.")
        receipt_path.parent.mkdir(parents=True, exist_ok=True)
        stream = receipt_path.open("x", encoding="utf-8")
        # Only this exact exclusively created file is considered owned; an
        # existing foreign receipt is never accepted, replaced or truncated.
        plan = build_plan(args, reserved_receipt=receipt_path)
        receipt.update(plan)
        receipt["phase"] = "serial-guard"
        lock = Path(args.lock_file).resolve() if args.lock_file else Path(tempfile.gettempdir()) / "HoShader.NativePreview.UnitySerial-v2.lock"
        lease = SerialLease(lock, {"project": plan["project"], "executionReceipt": str(receipt_path)})
        lease.acquire()
        others = all_unity_processes(run_command)
        receipt["otherUnityProcesses"] = others
        need(not others, "Another Unity editor is still running; finish that actual editor process before launching this batch.")
        # Recheck immediately before Popen; imported configs and paths must not
        # drift while waiting on CPU preflight and the serial lease.
        need(file_pin(plan["configuration"]["path"]) == plan["configuration"], "Configuration changed immediately before launch.")
        need(not Path(plan["log"]).exists(), "Log appeared after preflight; refuse to overwrite it.")
        startup = subprocess.STARTUPINFO()
        startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startup.wShowWindow = subprocess.SW_HIDE
        receipt["phase"] = "launch"
        process = popen(plan["arguments"], cwd=plan["project"], stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, shell=False, close_fds=True, startupinfo=startup, creationflags=subprocess.CREATE_NO_WINDOW)
        receipt.update(phase="waiting-editor", unityStarted=True, unityPid=process.pid)
        code = process.wait()
        receipt.update(phase="editor-exited", unityExitCode=code, waitedForActualEditorProcess=True)
        need(code == 0, "The actual Unity editor exited with code " + str(code) + ".")
        need(Path(plan["log"]).is_file(), "Unity exited without producing its fresh log.")
        receipt["logFile"] = file_pin(plan["log"])
        # This receipt proves process execution only. The native session's own
        # terminal and independent raw/oracle audits determine GPU acceptance.
        receipt.update(passed=True, exitCode=0, phase="completed")
    except BaseException as error:
        receipt.update(exception=type(error).__name__ + ": " + str(error), phase="failed")
        if process is not None and process.poll() is None:
            leave_lease = True
            receipt["unityMayStillBeRunning"] = True
        if receipt.get("unityExitCode") not in (None, 0):
            receipt["exitCode"] = receipt["unityExitCode"]
    finally:
        receipt["completedUtc"] = utc_now()
        if receipt.get("arguments") and Path(receipt["log"]).is_file():
            try:
                receipt["logFile"] = file_pin(receipt["log"])
            except OSError as error:
                receipt["logReadException"] = str(error)
        if lease is not None and lease.acquired and not leave_lease:
            try:
                lease.release()
            except BaseException as error:
                receipt.update(passed=False, exitCode=2, phase="failed", cleanupException=type(error).__name__ + ": " + str(error))
        receipt["serialLeaseRetained"] = bool(lease is not None and lease.acquired)
        if stream is not None:
            json.dump(receipt, stream, indent=2)
            stream.write("\n")
            stream.close()
    return receipt


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity-editor", required=True)
    parser.add_argument("--project", required=True)
    parser.add_argument("--action", choices=("RunBatch", "BuildSceneOnly"), required=True)
    parser.add_argument("--launch")
    parser.add_argument("--log", required=True)
    parser.add_argument("--execution-receipt")
    parser.add_argument("--lock-file")
    args = parser.parse_args()
    result = run(args)
    print(json.dumps({key: result.get(key) for key in ("phase", "passed", "exitCode", "unityExitCode", "unityPid", "executionReceipt", "exception", "serialLeaseRetained")}, ensure_ascii=False), flush=True)
    raise SystemExit(result["exitCode"])


if __name__ == "__main__":
    main()
