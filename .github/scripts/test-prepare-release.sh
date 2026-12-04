#!/usr/bin/env bash
set -euo pipefail

script_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
repo_root=$(cd "$script_dir/../.." && pwd)
script="$script_dir/prepare-release.sh"
cleanup_dirs=()

trap 'if [ "${#cleanup_dirs[@]}" -gt 0 ]; then rm -rf "${cleanup_dirs[@]}"; fi' EXIT

fail() {
    echo "test-prepare-release: $1" >&2
    exit 1
}

assert_eq() {
    local expected=$1 actual=$2 label=$3
    if [ "$actual" != "$expected" ]; then
        fail "$label: expected $expected, got $actual"
    fi
}

write_fixture() {
    local root=$1 version=$2
    mkdir -p "$root/packaging/windows/installer" "$root/winui/WapFast.WinUI" "$root/packaging/release-notes"
    cat > "$root/Cargo.toml" <<EOF_FIXTURE
[package]
name = "wapfast"
version = "$version"
EOF_FIXTURE
    cat > "$root/Cargo.lock" <<EOF_FIXTURE
[[package]]
name = "wapfast"
version = "$version"
dependencies = []
EOF_FIXTURE
    cat > "$root/packaging/windows/installer/Cargo.toml" <<EOF_FIXTURE
[package]
name = "wapfast-installer"
version = "$version"
EOF_FIXTURE
    cat > "$root/packaging/windows/installer/Cargo.lock" <<EOF_FIXTURE
[[package]]
name = "wapfast-installer"
version = "$version"
dependencies = []
EOF_FIXTURE
    cat > "$root/winui/WapFast.WinUI/WapFast.WinUI.csproj" <<EOF_FIXTURE
<Project><PropertyGroup><Version>$version</Version></PropertyGroup></Project>
EOF_FIXTURE
}

make_repo() {
    local version=$1
    local dir
    dir=$(mktemp -d)
    cleanup_dirs+=("$dir")
    git init -q "$dir"
    git -C "$dir" config user.name Test
    git -C "$dir" config user.email test@example.com
    git -C "$dir" config core.autocrlf false
    write_fixture "$dir" "$version"
    git -C "$dir" add .
    git -C "$dir" commit -qm initial
    made_repo=$dir
}

commit_file() {
    local repo=$1 name=$2 subject=$3
    printf '%s\n' "$subject" > "$repo/$name"
    git -C "$repo" add "$name"
    git -C "$repo" commit -qm "$subject"
}

prepare() {
    (cd "$1" && bash "$script" Coobyk/wapfast)
}

assert_version_files() {
    local repo=$1 version=$2
    grep -Fq "version = \"$version\"" "$repo/Cargo.toml" || fail "Cargo.toml was not updated"
    grep -Fq "version = \"$version\"" "$repo/Cargo.lock" || fail "Cargo.lock was not updated"
    grep -Fq "version = \"$version\"" "$repo/packaging/windows/installer/Cargo.toml" || fail "installer Cargo.toml was not updated"
    grep -Fq "version = \"$version\"" "$repo/packaging/windows/installer/Cargo.lock" || fail "installer Cargo.lock was not updated"
    grep -Fq "<Version>$version</Version>" "$repo/winui/WapFast.WinUI/WapFast.WinUI.csproj" || fail "WinUI project was not updated"
}

# A normal main push increments the latest stable patch tag, updates every
# versioned file, and writes notes from the commits since that tag.
make_repo 0.22.3
repo=$made_repo
git -C "$repo" tag v0.22.3
commit_file "$repo" automated.txt "Release v9.9.9"
commit_file "$repo" fix.txt "Fix WinUI poll creation and delivery ticks"
output=$(prepare "$repo")
assert_eq 0.22.4 "$output" "patch version"
assert_version_files "$repo" 0.22.4
notes="$repo/packaging/release-notes/v0.22.4.md"
[ -f "$notes" ] || fail "release notes were not written"
grep -Fq -- "- Fix WinUI poll creation and delivery ticks" "$notes" || fail "notes miss the change"
if grep -Fq -- "- Release v9.9.9" "$notes"; then
    fail "notes include an automated release commit"
fi
grep -Fq "https://github.com/Coobyk/wapfast/releases/download/v0.22.4/wapfast-v0.22.4-x86_64-pc-windows-msvc.msi" "$notes" || fail "notes miss the x64 download"
grep -Fq "https://github.com/Coobyk/wapfast/compare/v0.22.3...v0.22.4" "$notes" || fail "notes miss the compare link"

# The real versioned files have the exact shapes the substitutions expect.
repo=$(mktemp -d)
cleanup_dirs+=("$repo")
git init -q "$repo"
git -C "$repo" config user.name Test
git -C "$repo" config user.email test@example.com
git -C "$repo" config core.autocrlf false
mkdir -p "$repo/packaging/windows/installer" "$repo/winui/WapFast.WinUI"
for file in \
    Cargo.toml \
    Cargo.lock \
    packaging/windows/installer/Cargo.toml \
    packaging/windows/installer/Cargo.lock \
    winui/WapFast.WinUI/WapFast.WinUI.csproj; do
    cp "$repo_root/$file" "$repo/$file"
done
git -C "$repo" add .
git -C "$repo" commit -qm initial
current=$(sed -n 's/^version = "\(.*\)"$/\1/p' "$repo/Cargo.toml" | head -n 1)
IFS=. read -r major minor patch <<< "$current"
expected="$major.$minor.$((patch + 1))"
git -C "$repo" tag "v$current"
commit_file "$repo" fix.txt "Fix WinUI poll creation and delivery ticks"
output=$(prepare "$repo")
assert_eq "$expected" "$output" "real-file patch version"
assert_version_files "$repo" "$expected"

# A deliberate minor or patch bump already present in Cargo.toml wins over
# incrementing the previous tag, so maintainers can still choose a version.
make_repo 0.23.0
repo=$made_repo
git -C "$repo" tag v0.22.9
echo "Curated release notes." > "$repo/packaging/release-notes/v0.23.0.md"
git -C "$repo" add packaging/release-notes/v0.23.0.md
git -C "$repo" commit -qm "Write release notes"
commit_file "$repo" feature.txt "Add a feature"
output=$(prepare "$repo")
assert_eq 0.23.0 "$output" "manifest-selected version"
assert_version_files "$repo" 0.23.0
grep -Fqx "Curated release notes." "$repo/packaging/release-notes/v0.23.0.md" || fail "curated release notes were overwritten"

# The first release has no previous stable tag to compare against.
make_repo 0.1.0
repo=$made_repo
commit_file "$repo" first.txt "First change"
output=$(prepare "$repo")
assert_eq 0.1.0 "$output" "first version"
grep -Fq "https://github.com/Coobyk/wapfast/releases/tag/v0.1.0" "$repo/packaging/release-notes/v0.1.0.md" || fail "first release notes miss the release link"

# Dirty tracked content is never rewritten or hidden inside the release commit.
make_repo 0.22.3
repo=$made_repo
git -C "$repo" tag v0.22.3
commit_file "$repo" fix.txt "Fix a bug"
printf '%s\n' dirty >> "$repo/Cargo.toml"
if prepare "$repo" >/dev/null 2>&1; then
    fail "dirty working tree was accepted"
fi
grep -Fq 'version = "0.22.3"' "$repo/Cargo.toml" || fail "dirty working tree was partially modified"

# Prerelease versions are for manual tag pushes. Leaving one in Cargo.toml
# must stop the automatic stable patch release rather than deadlock on the
# same prerelease tag after it is pushed once.
make_repo 0.23.0-rc.1
repo=$made_repo
git -C "$repo" tag v0.22.9
commit_file "$repo" fix.txt "Fix a bug"
if prepare "$repo" >/dev/null 2>&1; then
    fail "prerelease manifest version was accepted"
fi
grep -Fq 'version = "0.23.0-rc.1"' "$repo/Cargo.toml" || fail "prerelease manifest was modified"

echo "prepare-release tests passed"
