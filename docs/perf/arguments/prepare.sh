#!/bin/sh
# Use a clean checkout, or the original verified local installs for the three references.
set -eu
umask 077
root=$PWD/obj/perf
src=$PWD/docs/perf/arguments
mkdir -p "$root/packages" "$root/logs"
git diff --exit-code 011c06c -- CliWrap CliWrap.Signaler CliWrap.Tests CliWrap.Tests.Dummy Directory.*.props
if [ ! -e "$root/run/release" ]; then
    for arm in base candidate; do
        if [ "$arm" = base ]; then
            ref=a4788fcee81176c718ecb2b03962393fcddf7480
            tag=base
        else
            ref=ac085938a5287ae19fb1dbd53a95a7f1d67f7fed
            tag=perf.ac085938a528
        fi
        mkdir "$root/$arm-tree"
        git archive "$ref" | tar -xf - -C "$root/$arm-tree"
        (cd "$root/$arm-tree" && dotnet pack CliWrap -c Release -p:Version=3.12.0-$tag \
            -p:NuGetAudit=false -p:CSharpier_Bypass=true -o "$root/packages")
        sh docs/perf/install.sh "$arm" "3.12.0-$tag"
    done
    cache=$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: //')
    cp "$cache/cliwrap/3.12.0/cliwrap.3.12.0.nupkg" "$root/packages/"
    sh docs/perf/install.sh release 3.12.0
fi
dotnet nuget verify "$root/packages/cliwrap.3.12.0.nupkg" --all
version=3.12.0-args.$(git rev-parse --short=12 HEAD)
dotnet pack CliWrap -c Release -p:Version="$version" -p:NuGetAudit=false \
    -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=3.12.0 \
    -p:EnableStrictModeForBaselineValidation=true -o "$root/packages"
sh docs/perf/install.sh arguments "$version"
mkdir "$root/focus" "$root/paired"
cp "$root/release-client/Probe.csproj" "$root/focus/Focus.csproj"
cp "$src/Focus.cs" "$root/focus/"
(cd "$root/focus" && dotnet publish -c Release -o ../focused --source "$root/packages" \
    -p:RestorePackagesPath="$root/focus/cache" -p:NuGetAudit=false)
cp "$src/run.sh" "$root/paired/"
for arm in release base combined arguments; do
    from=$arm
    if [ "$arm" = combined ]; then from=candidate; fi
    dir=$root/paired/$arm
    mkdir "$dir"
    cp "$root/run/release"/Probe.* "$root/focused"/Focus.* "$dir/"
    cp "$root/run/$from/CliWrap.dll" "$dir/"
    cmp "$root/run/$from/CliWrap.dll" "$dir/CliWrap.dll"
    cmp "$root/run/release/Probe.dll" "$dir/Probe.dll"
    cmp "$root/focused/Focus.dll" "$dir/Focus.dll"
done
(cd "$root" && shasum -a 256 packages/*"$version".nupkg paired/*/CliWrap.dll \
    paired/release/Probe.dll paired/release/Focus.dll)
