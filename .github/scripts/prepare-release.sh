#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -ne 1 ]; then
    echo "usage: $0 <github-repository>" >&2
    exit 2
fi

repository=$1

require_clean_tree() {
    if ! git diff --quiet || ! git diff --cached --quiet; then
        echo "release preparation needs a clean tracked working tree" >&2
        exit 1
    fi
}

semver_tag() {
    grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$'
}

latest_stable_tag() {
    local tag
    while IFS= read -r tag; do
        if git merge-base --is-ancestor "$tag" HEAD 2>/dev/null; then
            printf '%s\n' "$tag"
            return
        fi
    done < <(git tag --list 'v*' | semver_tag | sort -Vr)
}

version_gt() {
    [ "$1" != "$2" ] && [ "$(printf '%s\n%s\n' "$1" "$2" | sort -V | head -n 1)" = "$2" ]
}

set_manifest_version() {
    local file=$1 version=$2
    VERSION="$version" perl -0pi -e 's/^version = "[^"]+"/version = "$ENV{VERSION}"/m or die "manifest version not found in $ARGV\n"' "$file"
}

set_lock_version() {
    local file=$1 package=$2 version=$3
    PACKAGE="$package" VERSION="$version" perl -0pi -e '
        my $package = quotemeta($ENV{PACKAGE});
        my $version = $ENV{VERSION};
        s/(\[\[package\]\]\nname = "$package"\nversion = ")[^"]+/$1 . $version/e
            or die "locked package $ENV{PACKAGE} not found in $ARGV\n";
    ' "$file"
}

set_csproj_version() {
    local file=$1 version=$2
    VERSION="$version" perl -0pi -e 's#<Version>[^<]+</Version>#<Version>$ENV{VERSION}</Version># or die "csproj version not found in $ARGV\n"' "$file"
}

write_versions() {
    local version=$1
    set_manifest_version Cargo.toml "$version"
    set_lock_version Cargo.lock wapfast "$version"
    set_manifest_version packaging/windows/installer/Cargo.toml "$version"
    set_lock_version packaging/windows/installer/Cargo.lock wapfast-installer "$version"
    set_csproj_version winui/WapFast.WinUI/WapFast.WinUI.csproj "$version"
}

write_release_notes() {
    local version=$1 previous_tag=$2
    local tag="v$version"
    local notes="packaging/release-notes/$tag.md"
    local subject
    local subjects=()
    local log_range

    if [ -f "$notes" ]; then
        return
    fi

    if [ -n "$previous_tag" ]; then
        log_range="$previous_tag..HEAD"
    else
        log_range="HEAD"
    fi
    while IFS= read -r subject; do
        case "$subject" in
            Release\ v*) continue ;;
        esac
        subjects+=("$subject")
    done < <(git log --no-merges --format=%s "$log_range")

    if [ "${#subjects[@]}" -eq 0 ]; then
        subjects=("Maintenance updates.")
    fi

    mkdir -p packaging/release-notes
    {
        echo "WapFast $version contains the latest changes from main."
        echo
        echo "**Download WapFast:** [Windows](https://github.com/$repository/releases/download/$tag/wapfast-$tag-x86_64-pc-windows-msvc.msi) · [Windows ARM](https://github.com/$repository/releases/download/$tag/wapfast-$tag-aarch64-pc-windows-msvc.msi) · [Windows setup.exe](https://github.com/$repository/releases/download/$tag/wapfast-$tag-x86_64-pc-windows-msvc-setup.exe) · [Windows ARM setup.exe](https://github.com/$repository/releases/download/$tag/wapfast-$tag-aarch64-pc-windows-msvc-setup.exe)"
        echo
        echo "## Changes"
        echo
        for subject in "${subjects[@]}"; do
            printf '%s\n' "- $subject"
        done
        echo
        if [ -n "$previous_tag" ]; then
            echo "**Full changelog**: https://github.com/$repository/compare/$previous_tag...$tag"
        else
            echo "**Full changelog**: https://github.com/$repository/releases/tag/$tag"
        fi
    } > "$notes"
}

require_clean_tree

current=$(sed -n 's/^version = "\(.*\)"$/\1/p' Cargo.toml | head -n 1)
if ! printf '%s\n' "$current" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$'; then
    echo "automatic main releases need a stable major.minor.patch version in Cargo.toml, got $current" >&2
    exit 1
fi
previous_tag=$(latest_stable_tag)
previous_version=${previous_tag#v}

if [ -z "$previous_version" ] || version_gt "$current" "$previous_version"; then
    version=$current
else
    IFS=. read -r major minor patch <<< "$previous_version"
    version="$major.$minor.$((patch + 1))"
fi

tag="v$version"
if git rev-parse -q --verify "refs/tags/$tag" >/dev/null; then
    echo "release tag already exists: $tag" >&2
    exit 1
fi

write_versions "$version"
write_release_notes "$version" "$previous_tag"
printf '%s\n' "$version"
