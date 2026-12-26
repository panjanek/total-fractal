#!/bin/bash
# Three 5 s motion tests, 720p30.
L=./bin/Release/net8.0-windows/lab.exe; O=D:/tmp/total-fractal-files/inventions/clips; S="--size 1280x720 --frames 150"
$L gpu fields/learn.glsl $S --ss 2 --view 0,0,6 --p .35,1.5,.6,3,5,-.1,4000,.1 --to 1.6,1.5,.6,3,5,-.1,4000,.1 --out $O/learning-rate.mp4
$L gpu fields/twodisk.glsl $S --ss 1 --view 0,0,2.3 --p 5,1.7,2,800,8,.4 --to 5,2.1489,2,800,8,.4 --tile 128 --out $O/disc-radius.mp4
$L gpu fields/holes.glsl $S --ss 2 --view 0,0,.8 --p 5,2,.32,0,30,14,0,0,1 --to 5,2,.32,72,30,14,0,0,1 --motion cycle --out $O/holes-orbit.mp4
