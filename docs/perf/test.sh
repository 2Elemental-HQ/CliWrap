#!/bin/sh
set -eu
root=$PWD/obj/perf
mkdir -p "$root/tmp"
dotnet build CliWrap.Tests -c Release -p:NuGetAudit=false
dotnet publish CliWrap.Tests.Dummy -r linux-arm64 --self-contained false -c Release \
    -p:NuGetAudit=false -o "$root/linuxdummy"
if [ "$#" = 0 ]; then set -- candidate release base source; fi
for arm in "$@"; do
    dest=$root/test-$arm
    mkdir "$dest"
    cp -R CliWrap.Tests/bin/Release/net11.0/. "$dest/"
    cp "$root/run/$arm/CliWrap.dll" "$dest/"
    cmp "$root/run/$arm/CliWrap.dll" "$dest/CliWrap.dll"
    # macOS apphost and Linux apphost run the same managed dummy.
    TESTINGPLATFORM_PIPE_DIRECTORY="$PWD" TMPDIR="$root/tmp/" \
        dotnet "$dest/CliWrap.Tests.dll" --maximum-parallel-tests 2 --output Minimal \
        >"$root/logs/mac-$arm" 2>&1 || echo "Check mac-$arm"
    cp "$root/linuxdummy/CliWrap.Tests.Dummy" "$dest/"
    docker run --init --rm --network none --cpus=4 --memory=2g --pids-limit=512 \
        -v "$dest:/input:ro" mcr.microsoft.com/dotnet/sdk:11.0.100 sh -ec '
        cp -R /input /tmp/test
        cd /tmp/test
        cmp CliWrap.dll /input/CliWrap.dll
        dotnet CliWrap.Tests.dll --maximum-parallel-tests 2 --output Minimal
        ' >"$root/logs/linux-$arm" 2>&1 || echo "Check linux-$arm"
done
