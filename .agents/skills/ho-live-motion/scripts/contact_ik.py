"""World-space IK on sampled rigid chains. Unity metres, Y up, quaternions xyzw."""
import struct
from pathlib import Path

import numpy as np
from scipy.spatial.transform import Rotation
from scipy.ndimage import gaussian_filter1d

from export_fbx import read_take

AXES = np.eye(3)
REFLECT = np.array([-1., 1., 1., 1., -1., -1., 1.])


def length(v):
    return np.linalg.norm(v, axis=-1)


def unit(v):
    return v / np.maximum(length(v)[..., None], 1e-12)


def mul(r, x):
    return (r @ np.asarray(x)[..., None])[..., 0]


def inv(r):
    return np.swapaxes(r, -1, -2)


def exp(v):
    return Rotation.from_rotvec(v.reshape(-1, 3)).as_matrix().reshape(v.shape[:-1] + (3, 3))


def log(r):
    return Rotation.from_matrix(r.reshape(-1, 3, 3)).as_rotvec().reshape(r.shape[:-2] + (3,))


def rotation(q):
    return Rotation.from_quat(q.reshape(-1, 4)).as_matrix().reshape(q.shape[:-1] + (3, 3))


def quaternion(r):
    return Rotation.from_matrix(r.reshape(-1, 3, 3)).as_quat().reshape(r.shape[:-2] + (4,))


def mix(a, b, w):
    return a + (b - a) * np.asarray(w)[..., None]


def runs(mask):
    edges = np.flatnonzero(np.diff(np.r_[False, mask, False].astype(int)))
    return zip(edges[::2], edges[1::2])


def consistent_angles(theta, w):
    """Choose the pole rotation continuously on each moving section."""
    out = theta.copy()
    for lo, hi in runs((w > 0.) & (w < 1.)):
        u = np.unwrap(theta[lo:hi])
        amount = w[lo:hi]*(1.-w[lo:hi])
        u -= 2*np.pi*round(np.average(u,weights=amount)/(2*np.pi))
        out[lo:hi] = u
    return out


def rotation_step(a, b, w):
    # The shortest arc per sample can alternate sides at 180 degrees. Pick a single
    # quaternion hemisphere along each fade. Full contact remains exact either way.
    w = np.asarray(w)
    delta = b @ inv(a)
    v = log(delta)
    if w.ndim == 1 and len(v) > 1:
        for lo, hi in runs((w > 0.) & (w < 1.)):
            if not np.any(length(v[lo:hi]) > 2.9):
                continue
            q = quaternion(delta[lo:hi])
            flip = np.sum(q[1:]*q[:-1], axis=1) < 0
            q[1:] *= np.cumprod(np.where(flip,-1.,1.))[:, None]
            u = w[lo:hi]
            if np.sum(q[:,3]*(u*(1.-u))) < 0:
                q *= -1
            ang = 2*np.arctan2(length(q[:,:3]), q[:,3])
            v[lo:hi] = unit(q[:,:3])*ang[:,None]
    return v * w[...,None]


def blend(a, b, w):
    return exp(rotation_step(a,b,w)) @ a


def project(v, axis):
    return v - axis * np.sum(v * axis, axis=-1, keepdims=True)


def perpendicular(axis):
    return unit(np.cross(axis, AXES[np.argmin(np.abs(axis), axis=-1)]))


def basis(direction, normal):
    z = unit(direction)
    x = unit(np.cross(normal, z))
    if np.any(length(x) < .9999):
        raise ValueError("Ambiguous orientation. Supply two non-parallel directions.")
    return np.stack((x, np.cross(z, x), z), axis=-1)


def swing(a, b):
    a, b = unit(a), unit(b)
    cross = np.cross(a, b)
    norm = length(cross)
    axis = np.where((norm > 1e-9)[..., None], unit(cross), perpendicular(a))
    return exp(axis * np.arctan2(norm, np.sum(a * b, axis=-1))[..., None])


def ease(u):
    u = np.clip(u, 0, 1)
    return u**3 * (10 + u * (-15 + 6*u))


def weights(t, interval):
    a, b, c, d = interval
    return (ease((t-a)/(b-a)) if a < b else (t >= a).astype(float)) * (
        ease((d-t)/(d-c)) if c < d else (t <= d).astype(float))


def bend_plane(a, b, c, aim, hint, amount, fps, smooth):
    """Transport the observed elbow/knee pole, including through a fully extended frame."""
    previous = unit(c-a)
    previous = np.where((length(previous) > .5)[:, None], previous, aim)
    pole = project(b-a, previous)
    ref = unit(pole)
    good = np.flatnonzero(length(pole) > np.minimum(length(b-a), length(c-b))*.055)
    if len(good):
        bad = np.flatnonzero(length(pole) <= np.minimum(length(b-a), length(c-b))*.055)
        for j in range(3):
            ref[bad, j] = np.interp(bad, good, ref[good, j])
    else:
        ref = perpendicular(previous) if hint is None else np.broadcast_to(hint, previous.shape)
    ref = project(ref, previous)
    ref = np.where((length(ref) > 1e-5)[:, None], unit(ref), perpendicular(previous))
    target = mul(swing(previous, aim), ref)
    if hint is not None:
        h = project(hint, aim)
        wanted = np.where((length(h) > 1e-6)[:, None], unit(h), target)
        # Signed rotation avoids a zero interpolant at opposing poles.
        angle = np.arctan2(np.sum(np.cross(target, wanted)*aim, axis=1), np.sum(target*wanted, axis=1))
        target = mul(exp(aim * (consistent_angles(angle,amount)*amount)[:, None]), target)
    if smooth > 0:
        low = project(gaussian_filter1d(target, smooth*fps, axis=0, mode="nearest"), aim)
        target = np.where((length(low) > 1e-5)[:, None], unit(low), target)
    return ref, target


def solve_two(a, b, c, destination, pole, hint_weight, weight, fps, smooth, reserve):
    """Return rigid rotations and positions. Unreachable requests stop at the reach boundary."""
    upper = b-a
    lower = c-b
    u, v = length(upper), length(lower)
    if np.min(np.minimum(u, v)) < 1e-6:
        raise ValueError("Zero-length segment in IK chain")
    r = destination-a
    aim = unit(r)
    aim = np.where((length(aim) > .5)[:, None], aim, unit(c-a))
    aim = np.where((length(aim) > .5)[:, None], aim, unit(upper))
    dist = length(r)
    safe = np.minimum(np.minimum(u, v)*.2, reserve)
    # Fade the *extra* bend margin. The original length is always attainable at weight zero.
    upper_limit = u + v - safe*weight
    lower_limit = np.abs(u-v) + safe*weight
    span = np.clip(dist, np.maximum(1e-8, lower_limit), upper_limit)
    old, new = bend_plane(a, b, c, aim, pole, hint_weight, fps, smooth)
    along = .5*(span + (u*u-v*v)/span)
    height = np.sqrt(np.maximum(0, u*u-along*along))
    mid = a + aim*along[:, None] + new*height[:, None]
    end = a + aim*span[:, None]
    # Transport twist with the bend plane instead of letting wrists or ankles mirror.
    before = unit(np.cross(unit(c-a), old))
    before = np.where((length(before) > .5)[:, None], before, perpendicular(unit(upper)))
    after = np.cross(aim, new)
    d1 = basis(mid-a, after) @ inv(basis(upper, before))
    d2 = basis(end-mid, after) @ inv(basis(lower, before))
    return mid, end, d1, d2, np.abs(dist-span)


class Take:
    """One sampled target avatar under a constant, non-destructive stage transform."""

    def __init__(self, path, origin=(0, 0, 0), yaw=0., scale=1., bones=None):
        self.path = Path(path)
        names, parents, self.fps, poses = read_take(self.path)
        self.names = names
        self.parents = np.array(parents, int)
        self.ids = {name:i for i, name in enumerate(names)}
        if bones:
            aliases = {name:self.ids[actual] for name, actual in bones.items()}
            if len(set(aliases.values())) != len(aliases):
                raise ValueError("A joint can serve only one role")
            self.ids.update(aliases)
        self.origin = np.asarray(origin, float)
        self.heading = exp(AXES[1]*np.deg2rad(yaw))
        self.scale = float(scale)
        if not 0 < scale <= 100 or self.origin.shape != (3,) or not np.all(np.isfinite(self.origin)):
            raise ValueError("Invalid stage transform")
        poses = poses.astype(float)*REFLECT
        self.rest = poses[0]
        self.p = mul(self.heading, poses[1:, :, :3]*scale) + self.origin
        self.r = self.heading @ rotation(poses[1:, :, 3:])
        self.raw = poses[1:]
        self.t = np.arange(len(self.p))/self.fps
        self.active = np.zeros((len(self.t), len(names)), bool)

    def index(self, role):
        if role not in self.ids:
            raise ValueError(f"{self.path.name} lacks {role}. Set the actor's bones map.")
        return self.ids[role]

    def subtree(self, root):
        ids = [root]
        for i in ids:
            ids.extend(np.flatnonzero(self.parents == i).tolist())
        return np.array(ids)

    def write(self, path):
        # Restore actor space. Never bake the placement or uniform scene scale twice.
        poses = np.concatenate((mul(inv(self.heading), self.p-self.origin)/self.scale,
                                quaternion(inv(self.heading) @ self.r)), axis=-1)
        poses[~self.active] = self.raw[~self.active]
        if not np.isfinite(poses).all():
            raise ValueError("Invalid result")
        with Path(path).open("xb") as stream:
            stream.write(b"HOTAKE01" + struct.pack("<iif", len(self.names), len(poses), self.fps))
            for name, parent, pose in zip(self.names, self.parents, self.rest):
                b = name.encode("utf-8")
                stream.write(struct.pack("<i",len(b)) + b + struct.pack("<i7f",parent,*pose))
            poses.astype("<f4").tofile(stream)

    def move(self, root, destination, turn, weight, exclude=None):
        """Rotate all children, including twist helpers and fingers, about an anatomical joint."""
        joints = self.subtree(root)
        if exclude is not None:
            joints = joints[~np.isin(joints, self.subtree(exclude))]
        ix = np.ix_(weight > 0, joints)
        delta = self.p[ix] - self.p[weight > 0, root, None, :]
        dr = turn[weight > 0, None]
        self.p[ix] = destination[weight > 0, None] + mul(dr, delta)
        self.r[ix] = dr @ self.r[ix]
        self.active[ix] = True


class Limb:
    def __init__(self, take, end):
        self.take = take
        self.name = end
        self.arm = end in ("LeftHand", "RightHand")
        if not self.arm and end not in ("LeftFoot", "RightFoot"):
            raise ValueError("Use LeftHand, RightHand, LeftFoot or RightFoot")
        self.side = end[:-4]
        upper, mid = ("UpperArm", "LowerArm") if self.arm else ("UpperLeg", "LowerLeg")
        self.i, self.j, self.k = (take.index(self.side + n) for n in (upper, mid, end[-4:]))
        if self.j not in take.subtree(self.i) or self.k not in take.subtree(self.j):
            raise ValueError("The chosen joints must form a continuous limb")
        self.a, self.b, self.c = take.p[:, [self.i, self.j, self.k]].transpose(1, 0, 2).copy()
        self.q = take.r[:, self.k].copy()
        self.reach = length(self.b-self.a) + length(self.c-self.b)

    def palm(self):
        """Anatomical frame: Z towards middle knuckle, Y out of palm, X = Y cross Z."""
        if not self.arm:
            raise ValueError("A palm frame requires a hand")
        index, mid, little = (self.take.p[:, self.take.index(self.side + finger + "Proximal")]
                              for finger in ("Index", "Middle", "Little"))
        up = mid-self.c
        sign = 1 if self.side == "Right" else -1
        return basis(up, sign*np.cross(up, index-little))

    def marker(self, bone, offset):
        """A point in end-effector local axes, per frame, including animated distal joints."""
        joint = self.take.index(bone or self.name)
        if joint not in self.take.subtree(self.k):
            raise ValueError("The marker must be attached to the end joint or one of its children")
        point = self.take.p[:, joint] + mul(self.take.r[:, joint], np.asarray(offset)*self.take.scale)
        return mul(inv(self.q), point-self.c)

    def pose(self, dest, orientation, weight, pole=None, pole_weight=1., smooth=.035,
             reserve=.0002, twist=.65, lead=1., follow=False):
        t = self.take
        amount = weight*pole_weight
        want = mix(self.c, dest, weight)
        turn = 1.-(1.-weight)**lead
        mid, end, d1, d2, miss = solve_two(self.a, self.b, self.c, want, pole, amount,
                                           weight, t.fps, smooth, reserve)
        # Smooth only the correction, bringing the exact incoming plane back at both edges.
        if smooth > 0:
            raw = solve_two(self.a, self.b, self.c, want, pole, amount, weight, t.fps, 0., reserve)
            delta = blend(raw[3], d2, weight) @ inv(raw[3])
            mid = self.a + mul(delta, raw[0]-self.a)
            d1, d2 = delta @ raw[2], delta @ raw[3]
        if follow:
            step = rotation_step(d2 @ self.q, orientation, turn)
            dh = exp(step) @ d2
        else:
            dh = blend(self.q, orientation, turn) @ inv(self.q)
            step = log(dh @ inv(d2))
        if self.arm and twist > 0:
            axis = unit(end-mid)
            fraction = np.sum(step*axis, axis=-1)
            d2 = exp(axis * (twist*np.clip(fraction, -1.4, 1.4))[:, None]) @ d2
        t.move(self.i, self.a, d1, weight, self.j)
        t.move(self.j, mid, d2, weight, self.k)
        t.move(self.k, end, dh, weight)
        return miss


def meet(desired, p, q, radius_p, radius_q):
    """Project a shared contact point onto the intersection of two reach balls.

    Disjoint balls fall back to the two nearest points, averaged. Each limb independently
    reports any residual. The same projection also works for unequal marker offsets.
    """
    dist = length(q-p)
    axis = unit(q-p)
    rp, rq = radius_p, radius_q
    def clamp(x, center, r):
        return center + unit(x-center)*np.minimum(length(x-center), r)[:, None]
    threshold = 1e-8
    x, y = clamp(desired, p, rp), clamp(desired, q, rq)
    use_x = length(x-q) <= rq + threshold
    use_y = length(y-p) <= rp + threshold
    along = .5*(dist + (rp*rp-rq*rq)/np.maximum(dist, 1e-10))
    rad = np.sqrt(np.maximum(0, rp*rp-along*along))
    tangent = project(desired-p, axis)
    tangent = np.where((length(tangent) > threshold)[:, None], unit(tangent), perpendicular(axis))
    circle = p + axis*along[:, None] + tangent*rad[:, None]
    answer = np.where(use_x[:, None], x, np.where(use_y[:, None], y, circle))
    near = .5*(p+q+axis*(rp-rq)[:, None])
    return np.where((dist > rp+rq)[:, None], near, answer)


def fit_opening(limb, markers, points, target, weight, max_degrees):
    """Rotate two finger roots by small amounts to match a fingertip distance.

    Use the least-squares angular correction in the original bend/spread planes.
    A bounded step never modifies a phalanx length. If a pose cannot meet both
    marks, its residual remains visible in the normal post-bake measurements.
    """
    actor = limb.take
    roots, axes, vectors, origins = [], [], [], []
    direction = unit(points[:,1]-points[:,0])
    for j, marker in enumerate(markers):
        name = marker.get("bone","")
        if name not in [limb.side+d+"Distal" for d in ("Thumb","Index","Middle","Ring","Little")]:
            raise ValueError("Opening fitting requires two distal finger markers on each hand")
        prefix = name[:-6]
        root = actor.index(prefix+"Proximal")
        middle = actor.index(prefix+"Intermediate")
        if (root not in actor.subtree(limb.k) or middle not in actor.subtree(root) or
                actor.index(name) not in actor.subtree(middle) or root in roots):
            raise ValueError("Finger markers require two distinct connected finger chains")
        origin = actor.p[:,root].copy()
        arm = points[:,j]-origin
        tangent = unit(actor.p[:,middle]-origin)
        # Remove roll. Rotating around this axis changes the opening most per degree.
        axis = unit(project(np.cross(arm,direction)*(2*j-1),tangent))
        axes.append(axis)
        origins.append(origin)
        vectors.append(arm)
        roots.append(root)
    current = length(points[:,1]-points[:,0])
    desired = current+(target-current)*weight
    theta = np.zeros((len(current),2))
    limit = np.deg2rad(max_degrees)*weight[:,None]
    for _ in range(7):
        arms = [mul(exp(axes[j]*theta[:,j,None]),vectors[j]) for j in range(2)]
        delta = origins[1]+arms[1]-origins[0]-arms[0]
        error = desired-length(delta)
        if np.max(np.abs(error[weight>0])) < 1.e-7:
            break
        direction = unit(delta)
        grad = np.stack([np.sum(direction*np.cross(axes[j],arms[j]),axis=1)*(2*j-1)
                         for j in range(2)],axis=1)
        change = grad*(error/(np.sum(grad*grad,axis=1)+1.e-7))[:,None]
        theta = np.clip(theta+change,-limit,limit)
    for j,root in enumerate(roots):
        actor.move(root,origins[j],exp(axes[j]*theta[:,j,None]),np.abs(theta[:,j]))
    return round(float(np.rad2deg(np.max(np.abs(theta)))),5)
