#!/bin/sh
set -eu
umask 077
root=$PWD/obj/perf
out=$PWD/docs/perf/arguments
cd "$root/paired"
raw=$root/paired-$1.raw
test ! -e "$raw"
case "$1" in
    mac)
        sh run.sh mac >"$raw"
        echo 'arm,block,i,argv,sent,write,out_expected,out_read,out_diff,out_offset,out_end,out_order,err_expected,err_read,err_diff,err_offset,err_end,err_order,exit,status,timeout' >"$out/documents.csv"
        sed -n 's/^document,//p' "$raw" >>"$out/documents.csv";;
    linux)
        docker run --init --rm --network none --memory=2g --pids-limit=512 \
            -v "$root/paired:/input:ro" mcr.microsoft.com/dotnet/sdk:11.0.100 sh -ec '
            cp -R /input /tmp/run
            cd /tmp/run
            for arm in release base combined arguments; do
                cmp "$arm/CliWrap.dll" "/input/$arm/CliWrap.dll"
                cmp "$arm/Probe.dll" /input/release/Probe.dll
                cmp "$arm/Focus.dll" /input/release/Focus.dll
            done
            sh run.sh linux
            ' >"$raw"
        head -1 "$out/../linux.csv" >"$out/duplex.csv"
        grep ',duplex,' "$raw" | grep -v '^failed,' >>"$out/duplex.csv";;
    *) exit 1;;
esac
echo 'arm,block,case,n,ns_op,total_B' >"$out/$1-micro.csv"
sed -n 's/^micro,//p' "$raw" >>"$out/$1-micro.csv"
if grep '^failed,' "$raw"; then exit 1; fi
