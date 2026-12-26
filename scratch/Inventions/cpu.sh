#!/bin/bash
# cpu.sh NAME COMMAND args... : a CPU experiment into tests/NAME.png
n=$1; c=$2; shift 2
./bin/Release/net8.0-windows/lab.exe $c --size 640x360 --out D:/tmp/total-fractal-files/inventions/tests/$n.png "$@" 2>&1 | grep -vE '^wrote'
