"""Check for an official Biandan MCP release and stage a verified bundle for the Windows client."""

import argparse
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import NamedTemporaryFile
from urllib.request import Request, urlopen
from zipfile import ZipFile

PROJECT = Path(__file__).resolve().parent.parent
OFFICIAL = "https://atomgit.com/biandangroup/biandan_MCP"
LATEST = "https://api.atomgit.com/api/v5/repos/biandangroup/biandan_MCP/releases/latest"
USER_AGENT = "Biandan-Windows-MCP-Sync"
WINDOWS_FILES = (
    "README.md", "biandan-mcp.exe", "copy-mcp-config.cmd", "start-biandan-mcp.cmd",
    "licenses/PyInstaller.txt", "licenses/Python.txt",
)
REFERENCE_FILES = (
    "README.md", "biandan_cloud.py", "biandan_http.py", "biandan_mcp.py",
    "biandan_recurrence.py", "biandan_renewal.py", "biandan_tools.py",
)
VERSION_FIELD = re.compile(rb'(internal const string Version=")([0-9]+\.[0-9]+\.[0-9]+)(";)')
RELEASE_TAG = re.compile(r"v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)")


def fetch(url, limit):
    request = Request(url, headers={"User-Agent": USER_AGENT})
    with urlopen(request, timeout=60) as response:
        content = response.read(limit + 1)
    if len(content) > limit:
        raise ValueError("Official release response exceeds its size limit.")
    return content


def release_version(tag):
    match = RELEASE_TAG.fullmatch(tag)
    if match is None:
        raise ValueError(f"Unrecognized upstream release tag: {tag!r}")
    return tuple(map(int, match.groups()))


def git(*args, checkout=None):
    command = ["git"]
    if os.name == "nt":
        command += ["-c", "http.sslBackend=openssl"]
    if checkout is not None:
        command += ["-C", str(checkout)]
    environment = {**os.environ, "GIT_TERMINAL_PROMPT": "0"}
    result = subprocess.run([*command, *args], check=True, text=True, stdout=subprocess.PIPE,
                            env=environment, timeout=180)
    return result.stdout.strip()


def refresh_checkout(project, commit, tag):
    checkout = project / "mcp_server" / "biandan_MCP"
    origin = OFFICIAL + ".git"
    if not (checkout / ".git").is_dir():
        checkout.parent.mkdir(parents=True, exist_ok=True)
        git("clone", "--", origin, str(checkout))
    elif git("remote", "get-url", "origin", checkout=checkout).rstrip("/") not in (OFFICIAL, origin):
        raise ValueError("The local MCP clone origin differs from the official repository.")
    if git("status", "--porcelain", checkout=checkout):
        raise ValueError("The local MCP clone has edits. Resolve them before refreshing it.")
    git("fetch", "--tags", "origin", checkout=checkout)
    if git("rev-parse", f"refs/tags/{tag}^{{commit}}", checkout=checkout) != commit:
        raise ValueError("The upstream tag does not point to the published release commit.")
    git("switch", "main", checkout=checkout)
    git("merge", "--ff-only", "origin/main", checkout=checkout)
    return checkout


def open_package(release, suffix, files):
    tag = release["tag_name"]
    name = f"biandan-mcp-preview-{tag[1:]}-{suffix}.zip"
    url = f"{OFFICIAL}/releases/download/{tag}/{name}"
    matches = [entry for entry in release["assets"] if entry.get("name") == name and entry.get("type") == "attach"]
    if len(matches) != 1 or matches[0].get("browser_download_url") != url:
        raise ValueError(f"Cannot identify the official package {name}.")
    asset = matches[0]
    digest = asset.get("digest", "")
    if not re.fullmatch(r"sha256:[a-fA-F0-9]{64}", digest):
        raise ValueError(f"The official package has no usable SHA-256: {name}.")
    archive = fetch(url, 64 * 1024 * 1024)
    if sha256(archive).hexdigest() != digest[7:].lower() or (asset.get("size") and len(archive) != asset["size"]):
        raise ValueError(f"Checksum or size mismatch: {name}.")
    with ZipFile(BytesIO(archive)) as package:
        if sorted(package.namelist()) != sorted(files):
            raise ValueError(f"Package layout changed: {name}. Check the new distribution before updating.")
        if sum(member.file_size for member in package.infolist()) > 64 * 1024 * 1024:
            raise ValueError(f"The expanded package is too large: {name}.")
        return {path: package.read(path) for path in files}


def write_atomic(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with NamedTemporaryFile(dir=path.parent, delete=False) as stream:
        temporary = Path(stream.name)
        stream.write(data)
    try:
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)


def stage_bundle(project, release, version_file, version_bytes, current):
    tag = release["tag_name"]
    version = tag[1:].encode("ascii")
    windows = open_package(release, "windows-x64", WINDOWS_FILES)
    reference = open_package(release, "python", REFERENCE_FILES)
    server_version = re.search(rb'^SERVER_VERSION = "([^"]+)"\r?$', reference["biandan_mcp.py"], re.M)
    if not windows["biandan-mcp.exe"].startswith(b"MZ") or server_version is None or server_version[1] != version:
        raise ValueError("The upstream packages do not contain the expected Windows executable and MCP version.")

    readme = project / "README.md"
    changes = {project / "backend" / file: data for file, data in windows.items()}
    changes.update({project / "reference" / file: data for file, data in reference.items()})
    changes[readme] = readme.read_bytes().replace(
        ("内置便单 MCP " + current).encode(), ("内置便单 MCP " + tag[1:]).encode())
    changes[version_file] = VERSION_FIELD.sub(lambda match: match[1] + version + match[3], version_bytes, count=1)
    previous = {file: file.read_bytes() if file.exists() else None for file in changes}
    written = []
    try:
        for file, data in changes.items():
            write_atomic(file, data)
            written.append(file)
    except OSError:
        for file in reversed(written):
            if previous[file] is None:
                file.unlink()
            else:
                write_atomic(file, previous[file])
        raise


def synchronize(project=PROJECT, apply=False):
    version_file = project / "src" / "Core" / "BundledBackend.cs"
    version_bytes = version_file.read_bytes()
    match = VERSION_FIELD.search(version_bytes)
    if match is None:
        raise ValueError("The bundled MCP version was not found in BundledBackend.cs.")
    current = match[2].decode("ascii")
    release = json.loads(fetch(LATEST, 1024 * 1024))
    tag = release["tag_name"]
    commit = release["target_commitish"]
    if not re.fullmatch(r"[a-f0-9]{40}", commit):
        raise ValueError("The upstream release does not specify an exact commit.")
    available = release_version(tag) > release_version("v" + current)
    if available and apply:
        refresh_checkout(project, commit, tag)
        stage_bundle(project, release, version_file, version_bytes, current)
    return {
        "bundled": current, "latest": tag, "upstream_commit": commit,
        "update_available": available, "bundle_staged": available and apply,
        "release_notes": release.get("body") or "",
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="Stage a newer upstream bundle in this checkout.")
    args = parser.parse_args()
    print(json.dumps(synchronize(apply=args.apply), ensure_ascii=True, indent=2))


if __name__ == "__main__":
    main()
