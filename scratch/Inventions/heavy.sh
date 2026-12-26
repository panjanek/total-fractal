#!/bin/bash
# The slow stills (atoms, chords, dice), one after another so the GPU stays responsive.
L=./bin/Release/net8.0-windows/lab.exe; O=D:/tmp/total-fractal-files/inventions/shots
g() { n=$1; f=$2; shift 2; $L gpu fields/$f.glsl --out $O/$n.png "$@"; }
g chain-snap snap --size 1600x900 --ss 2 --view -2.5,1.2,1.2 --p 10,3,14000,8,0,2.6,0 --tile 32
g chord-basins-settled chords --size 1600x900 --ss 1 --view .5,.5,.33 --p 6,1,8,1,.85,3000,.006 --tile 32
g freezing-atoms quench --size 1280x720 --ss 2 --view 0,0,2.9 --p 7,1,2500,9,11,1 --tile 32
g atom-on-crystal ljsurface --size 1280x720 --ss 2 --view .5,.1,.55 --p 0,1,60,9,1.12,0,2 --tile 64
g three-sided-die dice --size 1280x720 --ss 2 --view 0,2.6,2.6 --p .5,3,9,.5,.1 --tile 64
