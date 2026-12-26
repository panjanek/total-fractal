#!/bin/bash
# The quick final stills.
L=./bin/Release/net8.0-windows/lab.exe; O=D:/tmp/total-fractal-files/inventions/shots; S="--size 1920x1080"
g() { n=$1; f=$2; shift 2; $L gpu fields/$f.glsl $S --out $O/$n.png "$@"; }
c() { n=$1; f=$2; shift 2; $L $f $S --out $O/$n.png "$@"; }
( g holes-five holes --ss 3 --view 0,0,.8 --p 5,2,.32,35,30,14,0,0,1
  g holes-eight holes --ss 3 --view 0,0,.95 --p 8,2.1,.28,28,20,14,1,10,1
  g vortex-pairs vortexpairs --ss 2 --view 0,.45,.45 --p 80,8,4,.6,0 --tile 64
  g learning-rps learn --ss 3 --view 0,0,6 --p .8,1.5,.6,3,5,-.1,4000,.1 ) &
( g disc-puzzle-12 twodisk --ss 2 --view 0,0,1.9 --p 12,1.7,2,3000,3,.4 --tile 64
  g disc-puzzle-5 twodisk --ss 2 --view 0,0,2.3 --p 5,2.1489,2,4000,8,.4 --tile 64
  g quasicrystal crystal --ss 2 --view 0,.6,3.4 --p 0,2,900,8,3,10,0,0,.08 --tile 64
  g xor-network xornet --ss 2 --view 0,0,3 --p 0,1.5,0,400,8,4,1 --tile 64 ) &
( c zeta-primes zetaprimes --grow 1 --win 3000 --u0 .5 --u1 3.75
  c zeta-phase-cube zetaphases --scale .6
  c zeta-walk zetawalk --from 3000 --count 16000 --mode 2 --dt .00022 --scale .17 --by 1 --pal sunrise --cx .6
  c ring-of-atoms ring3 --e -.3 --t 20000 --orbits 140 --ring 3.7
  c ring-of-atoms-hot ring3 --e -.6 --t 20000 --orbits 140
  c learning-torus rps --mode 2 --t 2500 --orbits 5 --k0 .03 --k1 .3 --scale 1.35 --yaw 35 --pitch 25 ) &
wait
