#!/bin/bash
# try.sh NAME FIELD [args...]  -> tests/NAME.png ; sheet.sh makes a contact sheet
O=/d/tmp/total-fractal-files/inventions/tests; n=$1; f=$2; shift 2
./bin/Release/net8.0-windows/lab.exe gpu fields/$f.glsl --size 480x270 --ss 2 --out D:/tmp/total-fractal-files/inventions/tests/$n.png "$@" 2>&1 | grep -vE '^wrote' 
