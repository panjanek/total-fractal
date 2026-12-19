// Periodicity check (Brent): an orbit that has settled on an attracting cycle returns to a saved
// point; once seen, the point is inside the set and iterating on to maxIter is wasted work. The saved
// point is refreshed at doubling intervals, so any cycle period is caught soon after convergence.
// Makes high iteration limits (needed to resolve slowly escaping "dust") cheap for solid interiors.
bool periodic(float x, float y, inout vec2 saved, inout int lap, inout int lapCount)
{
    if (abs(x - saved.x) + abs(y - saved.y) < 1.0e-6 * (1.0 + abs(x) + abs(y)))
        return true;
    if (++lapCount >= lap)
    {
        lapCount = 0;
        lap *= 2;
        saved = vec2(x, y);
    }
    return false;
}
