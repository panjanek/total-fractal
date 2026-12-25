"""One unit-speed ray in a stadium with unit-radius semicircles."""

from math import atan2, cos, sin, sqrt, hypot, pi, tau

import numpy as np


def wall(s, a):
    """Point at fraction s along the wall, counterclockwise from the right tip."""
    u = (s % 1) * (tau + 4*a)
    if u < pi/2:
        return a + cos(u), sin(u)
    if u < pi/2 + 2*a:
        return a + pi/2 - u, 1
    if u < 1.5*pi + 2*a:
        return cos(u-2*a) - a, sin(u-2*a)
    if u < 1.5*pi + 4*a:
        return u - 3*a - 1.5*pi, -1
    return a + cos(u-4*a), sin(u-4*a)


def orbit(a, start, tangent, count):
    """Each row contains impact x, y, wall fraction, incoming length and tangential speed."""
    x, y = wall(start, a)
    nx, ny = x - min(a, max(-a, x)), y
    normal = -sqrt(1-tangent*tangent)
    u, v = normal*nx - tangent*ny, normal*ny + tangent*nx
    points = trace(a, (x, y), (u, v), count)
    points[0, 2] = start
    points[0, 4] = tangent
    return points


def trace(a, position, velocity, count):
    """Trace a unit velocity from any point. Only impacts have wall coordinates."""
    x, y = map(float, position)
    u, v = map(float, velocity)
    length = tau + 4*a
    points = np.empty((count, 5))
    points[0] = x, y, np.nan, 0, np.nan
    for i in range(1, count):
        side = 1 if v > 0 else -1
        t = (side-y)/v if v else float('inf')
        hit = x + t*u
        if abs(hit) <= a:
            x, y = hit, side
            nx, ny = 0, side
            s = (pi/2 + a - x if side > 0 else 1.5*pi + 3*a + x) / length
        else:
            c = a if hit > 0 else -a
            cross = (x-c)*v - y*u
            chord = sqrt(max(0, 1-cross*cross))
            t = chord - ((x-c)*u+y*v)
            nx, ny = u*chord + v*cross, v*chord - u*cross
            x, y = c+nx, ny
            if c > 0:
                s = atan2(y, nx)/length % 1
            else:
                s = (pi + 2*a + atan2(-y, -nx))/length
        points[i] = x, y, s, t, nx*v-ny*u
        twice = 2*(nx*u+ny*v)
        u, v = u-twice*nx, v-twice*ny
        speed = hypot(u, v)
        u, v = u/speed, v/speed
    return points
