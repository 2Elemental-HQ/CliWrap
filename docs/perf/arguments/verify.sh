#!/bin/sh
# Verify one unique installed assembly. Keep original test directories intact.
set -eu
umask 077
root=$PWD/obj/perf
arm=$1
if [ "$arm" = final ]; then
    git diff --exit-code 011c06c -- CliWrap CliWrap.Signaler CliWrap.Tests CliWrap.Tests.Dummy Directory.*.props
    version=3.12.0-args.$(git rev-parse --short=12 HEAD)
    dotnet pack CliWrap -c Release -p:Version="$version" -p:NuGetAudit=false \
        -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=3.12.0 \
        -p:EnableStrictModeForBaselineValidation=true -o "$root/packages"
    sh docs/perf/install.sh final "$version"
    (cd "$root" && shasum -a 256 packages/*"$version".nupkg run/final/CliWrap.dll)
fi
sh docs/perf/test.sh "$arm"
for os in mac linux; do
    grep -E '^  (total|failed|succeeded|skipped):' "$root/logs/$os-$arm"
    grep -q '^  failed: 0$' "$root/logs/$os-$arm"
done
dir=$root/compat-$arm
mkdir "$dir"
cp "$root/release-client/Probe.csproj" "$dir/Corpus.csproj"
cp docs/perf/checks/Corpus.cs "$dir/"
cd "$dir"
dotnet publish -c Release -o ../consumer-"$arm" --source "$root/packages" \
    -p:RestorePackagesPath="$dir/cache" -p:NuGetAudit=false
cd ../consumer-"$arm"
dotnet Corpus.dll >"$dir/release.txt"
cp "$root/run/$arm/CliWrap.dll" .
dotnet Corpus.dll >"$dir/$arm.txt"
cmp "$dir/release.txt" "$dir/$arm.txt"
cat "$dir/$arm.txt"
