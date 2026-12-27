#!/bin/sh
# Start in a clean checkout with the measured library sources.
set -eu
umask 077
root=$PWD/obj/perf
test ! -e "$root"
mkdir -p "$root/packages" "$root/logs"
candidate=ac085938a5287ae19fb1dbd53a95a7f1d67f7fed
git diff --exit-code "$candidate" -- CliWrap CliWrap.Signaler CliWrap.Tests CliWrap.Tests.Dummy Directory.Build.props Directory.Packages.props
for name in base source; do
    case $name in
        base) ref=a4788fcee81176c718ecb2b03962393fcddf7480;;
        source) ref=d248489423b8a600d7bac83668c82a9637fc95ee;;
    esac
    mkdir "$root/$name"
    git archive "$ref" | tar -xf - -C "$root/$name"
    (cd "$root/$name" && dotnet pack CliWrap -c Release -p:Version=3.12.0-$name \
        -p:NuGetAudit=false -p:CSharpier_Bypass=true -o "$root/packages")
done
v=3.12.0-perf.ac085938a528
dotnet pack CliWrap -c Release -p:Version="$v" -p:NuGetAudit=false \
    -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=3.12.0 \
    -p:EnableStrictModeForBaselineValidation=true -o "$root/packages"
cache=$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: //')
cp "$cache/cliwrap/3.12.0/cliwrap.3.12.0.nupkg" "$root/packages/"
dotnet nuget verify "$root/packages/cliwrap.3.12.0.nupkg" --all
sh docs/perf/install.sh release 3.12.0
sh docs/perf/install.sh source 3.12.0-source
sh docs/perf/install.sh base 3.12.0-base
sh docs/perf/install.sh candidate "$v"
(cd "$root" && shasum -a 256 packages/*.nupkg run/*/CliWrap.dll run/*/Probe.dll)
