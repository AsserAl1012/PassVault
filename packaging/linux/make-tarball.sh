#!/bin/sh
# Builds dist/threeward-<version>-linux-x64.tar.gz: both programs as single self-contained files
# (.NET inside - nothing to install first; glibc 2.27 or newer), install.sh, uninstall.sh, the
# menu entry, the icon, README.txt and the licence. Run it on Linux with the .NET 10 SDK, from anywhere.
set -e
repo=$(cd "$(dirname "$0")/../.." && pwd)
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/src/Directory.Build.props")
name="threeward-$version-linux-x64"
stage=$(mktemp -d)/$name
mkdir -p "$stage" "$repo/dist"

for project in PassVault.Cli PassVault.Linux; do
    dotnet publish "$repo/src/$project" -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true \
        -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "$stage" -v q -nologo
done
cp "$repo/packaging/linux/install.sh" "$repo/packaging/linux/uninstall.sh" "$repo/packaging/linux/threeward.desktop" \
   "$repo/packaging/linux/README.txt" "$stage/"
cp "$repo/brand/passvault-256.png" "$stage/threeward.png"
[ -f "$repo/LICENSE" ] && cp "$repo/LICENSE" "$stage/"
chmod 755 "$stage/install.sh" "$stage/uninstall.sh" "$stage/threeward" "$stage/threeward-gui"

tar -C "$(dirname "$stage")" -czf "$repo/dist/$name.tar.gz" "$name"
rm -rf "$(dirname "$stage")"
echo "$repo/dist/$name.tar.gz  ($(du -h "$repo/dist/$name.tar.gz" | cut -f1))"
