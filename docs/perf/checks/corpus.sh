#!/bin/sh
set -eu
root=$PWD/obj/perf
dest=$PWD/docs/perf
mkdir "$root/corpus"
cp "$root/release-client/Probe.csproj" "$root/corpus/Corpus.csproj"
cp "$dest/checks/Corpus.cs" "$root/corpus/"
cd "$root/corpus"
dotnet publish -c Release -o compiled --source "$root/packages" \
    -p:RestorePackagesPath="$PWD/cache" -p:NuGetAudit=false
echo 'arm,tokens,sha256' >"$dest/corpus.csv"
for arm in release source base candidate; do
    cp -R compiled "$arm"
    cp "$root/run/$arm/CliWrap.dll" "$arm/"
    dotnet "$arm/Corpus.dll" >"$arm.txt"
    sed "s/^/$arm,/" "$arm.txt" >>"$dest/corpus.csv"
    cmp release.txt "$arm.txt"
done
