#!/bin/sh
set -eu
# From the repository root, after packing. Use a fresh directory per build.
root=$PWD/obj/perf
name=$1
version=$2
dest=$root/$name-client
mkdir "$dest"
cp docs/perf/*.cs "$dest/"
cd "$dest"
cat >Probe.csproj <<END
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseAppHost>false</UseAppHost>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="CliWrap" VersionOverride="[$version]" />
  </ItemGroup>
</Project>
END
dotnet publish -c Release -o "$root/run/$name" --source "$root/packages" \
    -p:RestorePackagesPath="$dest/cache" -p:NuGetAudit=false
cmp "cache/cliwrap/$version/lib/net11.0/CliWrap.dll" "$root/run/$name/CliWrap.dll"
