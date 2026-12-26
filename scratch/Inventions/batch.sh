#!/bin/bash
# Reads lines "NAME FIELD args..." on stdin and renders them, four at a time.
xargs -P 4 -L 1 ./try.sh
