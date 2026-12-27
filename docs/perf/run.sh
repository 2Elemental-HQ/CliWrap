#!/bin/sh
# Execute from the isolated install directory, one platform at a time.
set -eu
runtime=$(command -v dotnet)
run() { env -i DOTNET_TieredCompilation=0 "$runtime" "$@"; }
for block in 1 2 3 4 5 6 7 8; do
    case $block in
        1) order="release base candidate direct";;
        2) order="base candidate direct release";;
        3) order="candidate direct release base";;
        4) order="direct release base candidate";;
        5) order="direct candidate base release";;
        6) order="release direct candidate base";;
        7) order="base release direct candidate";;
        8) order="candidate base release direct";;
    esac
    for workload in short document duplex events soak profile; do
        for arm in $order; do
            client=$arm
            if [ "$arm" = direct ]; then client=release; fi
            if [ "$workload" = profile ]; then
                if [ "$arm" != direct ]; then
                    run "$client/Probe.dll" profile >profile.tmp
                    sed "1d;s/^/micro,$arm,$block,/" profile.tmp
                fi
            else
                reps=5
                if [ "$workload" = soak ]; then reps=-1; fi
                run "$client/Probe.dll" sample "$arm" "$block" "$workload" "$reps" ||
                    echo "failed,$arm,$block,$workload"
            fi
        done
    done
done
# Source rebuild is a separate provenance check.
for workload in short document duplex events; do
    run source/Probe.dll sample source 0 "$workload" 1
done
rm profile.tmp
