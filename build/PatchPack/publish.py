"""Publish one mod through the existing signed GitHub release."""

import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import time
import urllib.request
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
REPO = "mkiera/RainWorldPatches"
LEGACY = "mkiera/RainWorldCompanion"
TAG = "mod-patches"
CATALOG = "catalog.rwcatalog"
KEY = ROOT / "build/PatchPack/public-key.json"
PROJECT = ROOT / "build/PatchPack"
TOOL = PROJECT / "bin/Release/net9.0/PatchPack.dll"
PACK = re.compile(r"[0-9a-f]{64}\.rwpack")


def run(*args, data=None):
    return subprocess.run(args, cwd=ROOT, check=True, input=data, stdout=subprocess.PIPE).stdout.decode().strip()


def digest(data):
    return hashlib.sha256(data).hexdigest()


def tool(*args, key=None):
    return run("dotnet", TOOL, *args, data=key)


def build(project):
    print(f"Building {project}", flush=True)
    subprocess.run(["dotnet", "build", project, "-c", "Release", "--nologo", "-v:q",
                    "--disable-build-servers"], cwd=ROOT, check=True)


def assembly_for(mod):
    projects = [p for p in (ROOT / "patches").glob("*/*.csproj")
                if any(node.get("Value", "").lower() == mod
                       for node in ET.parse(p).iter("AssemblyMetadata") if node.get("Include") == "ModId")]
    if len(projects) != 1:
        raise ValueError(f"Expected one patch project declaring ModId {mod}.")
    project = projects[0]
    build(project)
    return Path(run("dotnet", "msbuild", project, "-p:Configuration=Release", "-getProperty:TargetPath"))


def signing_key():
    try:
        path = run("git", "config", "--path", "--get", "patchpack.signingFile")
    except subprocess.CalledProcessError:
        raise ValueError("Set patchpack.signingFile in this checkout's Git config.") from None
    return subprocess.run(["sops", "exec-env", path, 'printf "%s" "$RWC_PATCH_SIGNING_KEY"'],
                          check=True, stdout=subprocess.PIPE).stdout


class Release:
    def __init__(self, repository=REPO):
        self.repository = repository
        release = json.loads(run("gh", "api", f"repos/{self.repository}/releases/tags/{TAG}"))
        if release["draft"] or not release["prerelease"] or release["tag_name"] != TAG:
            raise ValueError("Expected the public mod-patches prerelease.")
        self.id = release["id"]

    def assets(self):
        pages = run("gh", "api", "--paginate", "--slurp",
                    f"repos/{self.repository}/releases/{self.id}/assets?per_page=100")
        return {a["name"]: a for page in json.loads(pages) for a in page}

    def rename(self, asset, name):
        run("gh", "api", "--method", "PATCH", f"repos/{self.repository}/releases/assets/{asset['id']}", "-f", f"name={name}")

    def upload(self, path, label):
        run("gh", "release", "upload", TAG, f"{path}#{label}", "--repo", self.repository)

    def download(self, name):
        limit = 12 * 1024 * 1024 if name.endswith(".rwpack") else 256 * 1024
        url = f"https://github.com/{self.repository}/releases/download/{TAG}/{name}"
        with urllib.request.urlopen(url, timeout=30) as response:
            data = response.read(limit + 1)
        if len(data) > limit:
            raise ValueError(f"Oversize release asset {name}")
        return data


def checked_download(release, asset):
    name = asset["name"]
    # GitHub can serve the previous catalog for a minute after the asset is renamed.
    delays = (0, 1, 3, 6, 10, 20, 30) if name == CATALOG else (0, 1, 3, 6)
    for attempt, delay in enumerate(delays):
        time.sleep(delay)
        try:
            data = release.download(name)
            if asset["digest"] == "sha256:" + digest(data):
                return data
        except OSError:
            if attempt == len(delays) - 1:
                raise
    raise ValueError(f"Public download differs from GitHub asset {name}.")


def read_feed(release, assets, folder):
    folder.mkdir()
    path = folder / CATALOG
    path.write_bytes(checked_download(release, assets[CATALOG]))
    catalog = json.loads(path.read_bytes())
    if len(catalog["Entries"]) > 512:
        raise ValueError("Too many catalog entries.")
    for entry in catalog["Entries"]:
        name = entry["Sha256"] + ".rwpack"
        if not PACK.fullmatch(name):
            raise ValueError("Invalid catalog filename.")
        (folder / name).write_bytes(checked_download(release, assets[name]))
    tool("verify", KEY, path)
    return catalog


def definitions(pack):
    patches = json.loads(base64.b64decode(pack["Definitions"], validate=True))
    for patch in patches:
        patch.setdefault("Beta", False)
    return patches


def archives(assets):
    return sorted((int(match[1]), asset) for name, asset in assets.items()
                      if (match := re.fullmatch(r"catalog-([1-9][0-9]*)\.rwcatalog", name)))


def recover(release, assets, work):
    if CATALOG in assets:
        return assets
    history = archives(assets)
    if not history:
        raise ValueError("No current or archived signed catalog.")
    number, old = history[-1]
    if f"catalog-{number + 1}.pending" not in assets:
        raise ValueError("Catalog missing without a pending update. Check the release.")
    feed = read_feed(release, {**assets, CATALOG: old}, work / "recovery")
    if feed["Revision"] != number:
        raise ValueError("Unexpected archived catalog revision.")
    if CATALOG not in release.assets():
        release.rename(old, CATALOG)
    return release.assets()


def previous_pack(release, assets, folder, current):
    for number, asset in reversed(archives(assets)):
        archived = folder.parent / f"history-{number}"
        feed = read_feed(release, {**assets, CATALOG: asset}, archived)
        entry = next((x for x in feed["Entries"] if x["ModId"] == current["ModId"]), None)
        if not entry:
            break
        if entry["Revision"] < current["Revision"]:
            return json.loads((archived / (entry["Sha256"] + ".rwpack")).read_bytes())
    # The first three releases kept their signed packs but did not archive catalogs.
    candidates = []
    for name, asset in assets.items():
        if asset.get("label") or not PACK.fullmatch(name) or (folder / name).exists():
            continue
        data = checked_download(release, asset)
        if digest(data) + ".rwpack" != name:
            raise ValueError(f"Invalid archived pack name {name}.")
        pack = json.loads(data)
        if pack["ModId"] == current["ModId"] and pack["Revision"] < current["Revision"]:
            candidates.append(pack)
            path = folder / name
            path.write_bytes(data)
            tool("verify", KEY, path)
    if not candidates:
        raise ValueError("No earlier signed pack. Use withdraw to disable this mod's first pack.")
    latest = max(p["Revision"] for p in candidates)
    previous, = [p for p in candidates if p["Revision"] == latest]
    return previous


def validate_update(current, new):
    old = {p["Number"]: p for p in definitions(current)} if current else {}
    ids = {p["Id"]: p["Number"] for p in old.values()}
    patches = definitions(new)
    for patch in patches:
        number, identity = patch["Number"], patch["Id"]
        prior = old.get(number)
        if ids.get(identity, number) != number or prior and prior["Id"] != identity:
            raise ValueError(f"Cannot reassign patch {number} or {identity}.")
        if prior and (patch["Revision"] < prior["Revision"] or
                      patch != prior and patch["Revision"] == prior["Revision"]):
            raise ValueError(f"Increase the revision for {identity}.")
    if old and old == {p["Number"]: p for p in patches}:
        print("No patch revision changed. Bump the affected patch for a code fix.")
        return False
    return True


def prepare(release, assets, work, action, mod, key_provider):
    live, output = work / "live", work / "next"
    catalog = read_feed(release, assets, live)
    entry = next((x for x in catalog["Entries"] if x["ModId"] == mod), None)
    current = json.loads((live / (entry["Sha256"] + ".rwpack")).read_bytes()) if entry else None
    if not current and action != "publish":
        raise ValueError(f"No pack for {mod}.")
    revision = current["Revision"] + 1 if current else 1
    args = ["--pack", mod, str(revision)]
    if action == "publish":
        args.append(assembly_for(mod))
    elif action == "rollback":
        previous = previous_pack(release, assets, live, current)
        print(f"Restoring {mod} pack {previous['Revision']} as revision {revision}.")
        if previous["Assembly"]:
            dll = work / "restore.dll"
            dll.write_bytes(base64.b64decode(previous["Assembly"], validate=True))
            args.extend([dll, "--api", str(previous["MinimumLoaderApi"])])
        else:
            args[0] = "--withdraw"
    else:
        if not current["Assembly"]:
            return None
        args[0] = "--withdraw"
    number = catalog["Revision"] + 1
    tool("prepare", "/dev/stdin", str(number), output, "--previous", live, *args, key=key_provider())
    tool("verify", KEY, output / CATALOG)
    entries = json.loads((output / CATALOG).read_bytes())["Entries"]
    changed = next(x for x in entries if x["ModId"] == mod)
    pack = output / (changed["Sha256"] + ".rwpack")
    new = json.loads(pack.read_bytes())
    if action == "publish" and not validate_update(current, new):
        return None
    print(f"Catalog {number}, {mod} revision {revision}, {len(definitions(new))} patches, {pack.name}")
    return number, pack


def stage(release, path, label):
    existing = release.assets().get(path.name)
    if not existing:
        release.upload(path, label)
        existing = release.assets()[path.name]
    if existing["digest"] != "sha256:" + digest(path.read_bytes()):
        raise ValueError(f"Conflicting upload {path.name}. Check for another publisher.")
    checked_download(release, existing)
    return existing


def promote(release, original, work, number, pack, source, action):
    label = f"Catalog {number} {action} {source}"
    stage(release, pack, f"{pack.name} {action} {source}")
    replace_catalog(release, original, work, number, (work / "next" / CATALOG).read_bytes(), label)


def replace_catalog(release, original, work, number, candidate, label):
    pending = work / f"catalog-{number}.pending"
    pending.write_bytes(candidate)
    staged = stage(release, pending, label)
    assets = release.assets()
    old = original[CATALOG]
    if assets[CATALOG]["id"] != old["id"] or assets[CATALOG]["digest"] != old["digest"]:
        raise ValueError("Feed changed during publication. Start again with the latest catalog.")
    try:
        release.rename(old, f"catalog-{number - 1}.rwcatalog")
        release.rename(staged, CATALOG)
    except (Exception, KeyboardInterrupt):
        active = release.assets().get(CATALOG)
        if not active:
            release.rename(old, CATALOG)
        if not active or active["id"] != staged["id"]:
            raise
    read_feed(release, release.assets(), work / "downloaded")
    if (work / "downloaded" / CATALOG).read_bytes() != candidate:
        raise ValueError("Public feed changed. Check it before retrying.")
    print(f"Published and verified catalog {number}.")


def sync(primary, mirror, work, dry_run=False):
    work.mkdir()
    source = primary.assets()
    live = read_feed(primary, source, work / "source")
    target = mirror.assets()
    if not dry_run:
        target = recover(mirror, target, work)
    old = read_feed(mirror, target, work / "old")
    data = (work / "source" / CATALOG).read_bytes()
    if (work / "old" / CATALOG).read_bytes() == data:
        return
    number = live["Revision"]
    if old["Revision"] + 1 != number:
        raise ValueError("Unexpected catalog divergence. Check both signed feeds.")
    prior = source.get(f"catalog-{number - 1}.rwcatalog")
    if not prior or prior["digest"] != target[CATALOG]["digest"]:
        raise ValueError("The old feed does not match the archived catalog.")
    if dry_run:
        raise ValueError("Companion mirror behind. Run publish.py sync.")
    for path in (work / "source").glob("*.rwpack"):
        stage(mirror, path, source[path.name].get("label") or "")
    replace_catalog(mirror, target, work, number, data, source[CATALOG].get("label") or "")
    print("Verified the Companion mirror.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["publish", "rollback", "withdraw", "sync"])
    parser.add_argument("mod", nargs="?")
    parser.add_argument("--dry-run", action="store_true", help="Verify the signed candidate without uploading.")
    args = parser.parse_args()
    if (args.action == "sync") != (args.mod is None):
        parser.error("Specify one mod for publish, rollback or withdraw, and none for sync.")
    if run("git", "status", "--porcelain"):
        raise ValueError("Commit the intended changes and use a clean checkout.")
    source = run("git", "rev-parse", "HEAD")
    os.environ.setdefault("DOTNET_ROLL_FORWARD", "Major")
    if args.action == "publish":
        run(sys.executable, ROOT / "build/catalogue.py", "--check")
    build(PROJECT)
    release = Release()
    mirror = Release(LEGACY)
    assets = release.assets()
    scratch = ROOT / ".tmp"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch) as directory:
        work = Path(directory)
        if not args.dry_run:
            assets = recover(release, assets, work)
        if args.action == "sync":
            sync(release, mirror, work / "sync", args.dry_run)
            print("Both signed feeds match.")
            return
        sync(release, mirror, work / "preflight", dry_run=True)
        result = prepare(release, assets, work, args.action, args.mod.lower(), signing_key)
        if not result:
            print("No changes to publish.")
        elif args.dry_run:
            print("Dry run. No assets uploaded.")
        else:
            if run("git", "status", "--porcelain") or run("git", "rev-parse", "HEAD") != source:
                raise ValueError("Source changed while preparing the pack.")
            promote(release, assets, work, *result, source, args.action)
            sync(release, mirror, work / "mirror")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, subprocess.CalledProcessError) as error:
        sys.exit(f"Patch release error: {error}")
