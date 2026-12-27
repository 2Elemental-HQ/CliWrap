#!/bin/sh
set -eu
root=$PWD/obj/perf
dest=$PWD/docs/perf
mkdir "$root/check"
for arm in release base candidate; do
    project="$root/check/$arm"
    mkdir "$project"
    cp "$root/$arm-client/Probe.csproj" "$project/Check.csproj"
    cp "$dest/checks/Check.cs" "$project/"
    (cd "$project" && dotnet publish -c Release -o "$root/run/check-$arm" \
        --source "$root/packages" -p:RestorePackagesPath="$project/cache" -p:NuGetAudit=false)
    cmp "$root/run/check-$arm/CliWrap.dll" "$root/run/$arm/CliWrap.dll"
done
cd "$root/run"
runtime=$(command -v dotnet)
echo 'arm,input_B,trials,failures' >"$dest/doc-check.csv"
echo 'os,arm,case,n,thread_B_total,process_B_total' >"$dest/sync.csv"
for arm in release base candidate; do
    env -i DOTNET_TieredCompilation=0 "$runtime" "check-$arm/Check.dll" documents >"$root/logs/check-$arm"
    sed "s/^/$arm,/" "$root/logs/check-$arm" >>"$dest/doc-check.csv"
    env -i DOTNET_TieredCompilation=0 "$runtime" "check-$arm/Check.dll" sync >"$root/logs/sync-$arm"
    sed "s/^/mac,$arm,/" "$root/logs/sync-$arm" >>"$dest/sync.csv"
    docker run --init --rm --network none --memory=2g --pids-limit=512 \
        -v "$root/run/check-$arm:/input:ro" mcr.microsoft.com/dotnet/sdk:11.0.100 sh -ec '
        cp -R /input /tmp/check
        cd /tmp/check
        env -i DOTNET_TieredCompilation=0 "$(command -v dotnet)" Check.dll sync
        ' >"$root/logs/sync-linux-$arm"
    sed "s/^/linux,$arm,/" "$root/logs/sync-linux-$arm" >>"$dest/sync.csv"
done
