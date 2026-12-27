#!/bin/sh
set -eu
runtime=$(command -v dotnet)
invoke() { env -i DOTNET_TieredCompilation=0 "$runtime" "$@"; }
for block in 1 2 3 4 5 6 7 8; do
    case $block in
        1|7) order="release base arguments combined";;
        2|8) order="base combined release arguments";;
        3|5) order="combined arguments base release";;
        4|6) order="arguments release combined base";;
    esac
    for arm in $order; do
        invoke "$arm/Focus.dll" measure "$arm" "$block" || echo "failed,micro,$arm,$block"
    done
    for arm in $order; do
        if [ "$1" = mac ]; then
            invoke "$arm/Focus.dll" documents "$arm" "$block" || echo "failed,document,$arm,$block"
        else
            invoke "$arm/Probe.dll" sample "$arm" "$block" duplex 5 || echo "failed,duplex,$arm,$block"
        fi
    done
done
