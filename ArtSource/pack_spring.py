"""Extract a compact, looping displacement field from bake_spring.py's liquid meshes.

Run in normal Python with NumPy and SciPy. Grid axes are (frame, cross-stream,
along-stream). Y in Blender becomes the game's cross-stream coordinate. The
incoming jet and ballistic droplets are drawn separately in the game.
"""
from pathlib import Path
import argparse

import numpy as np
from scipy import ndimage
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components

N = 64
WIDTH = .64
FRAMES = 90
OVERLAP = 18
AXIS = (np.arange(N) + .5 - N / 2) * (WIDTH / N)
RADIUS = np.hypot(AXIS[:, None], AXIS[None, :])


def dominant_surface(p, t):
    # Airborne beads are separate islands. They would make tall one-pixel spikes.
    graph = csr_matrix((np.ones(t.size, np.int8), (t.ravel(), t[:, [1, 2, 0]].ravel())),
                       shape=(len(p), len(p)))
    _, cells = connected_components(graph, directed=False)
    connected = cells[t[:, 0]] == np.bincount(cells).argmax()
    return p[t[connected]]


def sample_surface(mesh):
    """Vertical triangle intersections at texel centres, keeping the upper envelope."""
    # Keep just the top surfaces within the footprint of the splash.
    mesh = mesh[(mesh[:, :, 2].max(axis=1) > -.133) & (mesh[:, :, 2].min(axis=1) < .145)]
    lo = np.maximum(0, np.ceil((mesh[:, :, :2].min(axis=1) - AXIS[0]) * N / WIDTH)).astype(int)
    hi = np.minimum(N, 1 + np.floor((mesh[:, :, :2].max(axis=1) - AXIS[0]) * N / WIDTH)).astype(int)
    counts = np.maximum(0, hi - lo)
    area = counts.prod(axis=1)
    faces = np.repeat(np.arange(len(area)), area)
    offset = np.arange(len(faces)) - np.repeat(area.cumsum() - area, area)
    dy, dx = np.divmod(offset, counts[faces, 0])
    x, y = lo[faces, 0] + dx, lo[faces, 1] + dy
    a, b, c = mesh[faces].transpose(1, 2, 0)
    u, v = b - a, c - a
    rx, ry = AXIS[x] - a[0], AXIS[y] - a[1]
    det = u[0] * v[1] - v[0] * u[1]
    # Top-facing triangles only. The underside lies below the pool.
    divisor = np.where(det > 0, det, 1.)
    s = (rx * v[1] - ry * v[0]) / divisor
    t = (ry * u[0] - rx * u[1]) / divisor
    valid = (det > 0) & (s >= 0) & (t >= 0) & (s + t <= 1)
    z = a[2] + s * u[2] + t * v[2]
    h = np.full((N, N), np.nan)
    np.fmax.at(h, (y[valid], x[valid]), z[valid])
    if np.isnan(h).mean() > .20:
        raise ValueError("Incomplete liquid surface. Check the initial pool and inflow")
    h = h[tuple(ndimage.distance_transform_edt(np.isnan(h), return_distances=False,
                                                return_indices=True))]
    # Remove broad surges from the finite tank. The floor shader supplies the
    # long waves, so keep the short crests and cavities at this impact.
    h -= np.median(h[(RADIUS > .1) & (RADIUS < .25)])
    h = np.clip(h, -.10, .145)
    return h - .52 * ndimage.gaussian_filter(h, 6.5)


def smoothstep(t):
    t = np.clip(t, 0., 1.)
    return t * t * (3. - 2. * t)


def sample(path):
    with np.load(path) as mesh:
        h = sample_surface(dominant_surface(mesh['p'], mesh['t']))
    # Under the jet the liquid forms a small cavity. Remove the top of the
    # column, which would otherwise project down onto its own point of impact.
    r = smoothstep((RADIUS - .014) / .031)
    # The thinnest tread has 18 mm of water. Ease the deepest troughs into
    # that space without flattening the tips of the crests or hitting stone.
    h = np.where(h < 0, .011 * np.tanh(h / .013), .091 * np.tanh(h / .085))
    h = r * h - .009 * (1 - r)
    return h * (1 - smoothstep((RADIUS - .225) / .08))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('bake', type=Path)
    parser.add_argument('--output', type=Path, default=Path(__file__).resolve().parents[1] /
                        'Assets/Resources/Materials/SpringSurface.bytes')
    args = parser.parse_args()
    paths = sorted(args.bake.glob("surface*.npz"))
    if len(paths) < FRAMES + OVERLAP + 20:
        parser.error("Expected at least 20 frames of warmup before the loop")
    heights = np.stack([sample(path) for path in paths[-(FRAMES + OVERLAP):]])
    # Overlap two moving sections before smoothing the time axis across the seam.
    blend = smoothstep(np.linspace(0, 1, OVERLAP))[:, None, None]
    loop = heights[:FRAMES].copy()
    loop[:OVERLAP] = loop[:OVERLAP] * blend + heights[FRAMES:] * (1 - blend)
    loop = ndimage.gaussian_filter(loop, (.48, .79, .79), mode=('wrap', 'nearest', 'nearest'))
    # Half a millimetre per unit. Zero displacement = 64. The shader interpolates
    # across time as well as space, including the final-to-first frame interval.
    packed = np.clip(np.rint(loop * 2000) + 64, 0, 255).astype(np.uint8)
    rms = np.sqrt(np.mean((np.roll(loop, 1, axis=0) - loop)**2, axis=(1, 2)))
    if rms.mean() < .00012 or rms[0] > 2.25 * np.median(rms):
        raise ValueError("Static surface or discontinuous loop")
    if packed.min() == 0 or packed.max() == 255:
        raise ValueError("Clipped displacement samples")
    if packed.max() < 96 or np.any(packed[:, (0, -1)] != 64) or np.any(packed[:, :, (0, -1)] != 64):
        raise ValueError("Weak splash or raised boundary")
    print(f"RMS step {rms.mean()*1000:.2f} mm, wrap {rms[0]*1000:.2f} mm. Saving {packed.size} bytes.")
    args.output.write_bytes(packed.tobytes())


if __name__ == "__main__":
    main()
