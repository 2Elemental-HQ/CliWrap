#!/bin/sh
set -eu
root=$PWD/obj/perf
dest=$PWD/docs/perf
cp "$dest/run.sh" "$root/run/"
cd "$root/run"
test ! -e "$root/$1.raw"
case $1 in
    mac) sh run.sh >"$root/mac.raw";;
    linux) docker run --init --rm --network none --memory=2g --pids-limit=512 \
        -v "$root/run:/input:ro" mcr.microsoft.com/dotnet/sdk:11.0.100 sh -ec '
        cp -R /input /tmp/run
        cd /tmp/run
        for a in base source candidate release; do
            cmp "$a/CliWrap.dll" "/input/$a/CliWrap.dll"
        done
        sh run.sh
        ' >"$root/linux.raw";;
    *) exit 1;;
esac
{
    echo 'arm,block,case,i,us,B,cpu_us,child_us,peak,child_peak,live0,live1,fd0,fd1,g0,g1,g2,mid_us,mid_B'
    grep -Ev '^(micro|failed),' "$root/$1.raw"
} >"$dest/$1.csv"
{
    echo 'arm,block,case,n,ns_op,B_op,cpu_ns_op'
    sed -n 's/^micro,//p' "$root/$1.raw"
} >"$dest/$1-micro.csv"
sed -n 's/^failed,//p' "$root/$1.raw" >"$root/logs/failed-$1"
