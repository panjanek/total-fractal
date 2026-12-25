"""One illustrative, constant-speed ball in the changing table of the inset."""

from collections import deque
from math import cos, sin, hypot, radians, tau

FPS = 30
STEPS = 60
STRIDE = 5
TRAIL = 36 * STEPS // STRIDE  # 1.2 seconds at 30 fps
BALL = 4.8


def scale(half_width):
    return min(144 / half_width, 82)


def clearance(x, y, a, b, rx, ry):
    """Signed clearance and inward unit normal of a rounded box.

    For stretched corners the clearance is conservative. Its zero and
    surface normal are exact. The small inset ball needs a visual margin.
    """
    sx, sy = (1 if x >= 0 else -1), (1 if y >= 0 else -1)
    dx, dy = abs(x) - a, abs(y) - b
    u, v = dx + rx, dy + ry
    if u > 0 and v > 0:
        if rx > 0 and ry > 0:
            length = hypot(u/rx, v/ry)
            nx, ny = u/(rx*rx), v/(ry*ry)
            n = hypot(nx, ny)
            return (1-length)*min(rx, ry), -sx*nx/n, -sy*ny/n
        n = hypot(u, v)
        return -n, -sx*u/n, -sy*v/n
    return (-dx, -sx, 0) if dx > dy else (-dy, 0, -sy)


def boundaries(x, y, wall, inserts):
    yield clearance(x, y, *wall)
    for ox, oy, a, r, angle in inserts:
        c, s = cos(radians(angle)), sin(radians(angle))
        u, v = x - ox, y - oy
        d, nx, ny = clearance(c*u+s*v, c*v-s*u, a, a, r, r)
        yield -d, -nx*c+ny*s, -ny*c-nx*s


def space(x, y, wall, inserts):
    return min(boundaries(x, y, wall, inserts), key=lambda contact: contact[0])


def interpolate(a, b, t):
    return [u + (v-u)*t for u, v in zip(a, b, strict=True)]


def trace(tables, seed, fps=FPS):
    """Substep the reflections as the walls move. Yield a rolling trail per video frame."""
    if fps not in (30, 60):
        raise ValueError("Unsupported inset frame rate")
    steps = STEPS * FPS // fps
    wall, holes = tables[0]["Wall"], tables[0]["Obstacles"]
    rad = BALL / scale(wall[0])
    for i in range(120):
        x = wall[0] * (1.84 * ((seed*.113 + .618034*i) % 1) - .92)
        y = 1.84 * ((seed*.279 + .414214*i) % 1) - .92
        if space(x, y, wall, holes)[0] > rad + .12:
            break
    else:
        raise ValueError("No free launch point in the first table")
    angle = tau * (seed*.381966 % 1)
    vx, vy = cos(angle), sin(angle)
    trail = deque([(x, y)], maxlen=TRAIL)
    previous = tables[0]
    for i, current in enumerate(tables):
        for j in range(1, steps+1) if i else ():
            t = j / steps
            wall = interpolate(previous["Wall"], current["Wall"], t)
            holes = [interpolate(a, b, t) for a, b in zip(previous["Obstacles"], current["Obstacles"], strict=True)]
            # Keep the apparent speed similar across narrow and wide tables.
            px = scale(wall[0])
            travel = 1775 / (px * fps * steps)
            rad = BALL / px
            x, y = x + vx*travel, y + vy*travel
            for _ in range(5):
                d, nx, ny = space(x, y, wall, holes)
                if d >= rad - 1e-8:
                    break
                x, y = x + (rad-d)*nx, y + (rad-d)*ny
                dot = vx*nx + vy*ny
                if dot < 0:
                    vx, vy = vx-2*dot*nx, vy-2*dot*ny
            if j % STRIDE == 0:
                trail.append((x, y))
        if space(x, y, wall, holes)[0] < rad - .005:
            raise ValueError(f"Pinched ball at frame {i}, choose a different seed")
        yield list(trail)
        previous = current
