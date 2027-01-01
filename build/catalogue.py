import argparse
import json
import re
from pathlib import Path
from urllib.parse import quote
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
FEED = "https://github.com/mkiera/RainWorldPatches/releases/tag/mod-patches"
COMPANION = "https://github.com/mkiera/RainWorldCompanion"
CLIPS = "https://github.com/mkiera/RainWorldPatches-clips/blob/main"


def cell(text):
    return " ".join(text.split()).replace("|", r"\|")


def upstream(info):
    url = info.get("upstream")
    if not url:
        return ""
    if not re.fullmatch(r"https://[\w./-]+/\d+", url):
        raise ValueError(f"Expected a link to a numbered pull request, got {url}")
    return f"[#{url.split('/')[-1]}]({url})"


def source_links(folder):
    links = {}
    for path in sorted(folder.rglob("*.cs")):
        relative = path.relative_to(folder)
        if {"bin", "obj"}.intersection(relative.parts):
            continue
        for line, text in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
            if match := re.search(r":\s*\w*Patch\(\s*(\d+)\s*(?=[,)])", text):
                number = int(match[1])
                if number in links:
                    raise ValueError(f"{folder}: multiple classes for patch {number}")
                links[number] = f"{quote(relative.as_posix())}#L{line}"
    return links


def mod_page(path, all_ids, all_numbers):
    folder = path.parent
    manifest = ET.parse(path, parser=ET.XMLParser(target=ET.TreeBuilder(insert_comments=True))).getroot()
    meta = folder / "catalogue.json"
    data = json.loads(meta.read_text(encoding="utf-8")) if meta.exists() else {}
    extra = data.get("patches", {})
    retired = data.get("retired", {})
    clips = set(data.get("clips", []))
    name = cell(data.get("name", manifest.attrib["assembly"]))
    builds = {}
    for index, node in enumerate(manifest):
        if node.tag == "module":
            key = node.attrib["id"].lower()
            following = manifest[index + 1] if index + 1 < len(manifest) else None
            label = following.text if following is not None and following.tag is ET.Comment else key
            builds[key] = cell(label)
    links = source_links(folder)
    groups = {}
    active = set()
    beta_count = 0
    used = {int(item["number"]) for item in retired.values()}
    if len(used) != len(retired):
        raise ValueError(f"{path}: duplicate retired number")
    for patch in sorted(manifest.findall("patch"), key=lambda p: -int(p.attrib["number"])):
        attrs = patch.attrib
        key, number = attrs["id"], int(attrs["number"])
        if key in active or key in retired or number in used:
            raise ValueError(f"{path}: repeated patch ID or number {key} ({number})")
        used.add(number)
        active.add(key)
        info = extra.get(key, {})
        if "source" in info:
            src = (folder / info["source"]).resolve()
            if not src.is_file() or src.suffix != ".cs":
                raise ValueError(f"{key}: invalid source file {src}")
            link = quote(src.relative_to(folder.resolve()).as_posix())
        else:
            link = links.get(number)
        if not link:
            raise ValueError(f"{path}: specify source for {key} in catalogue.json")
        target = set(attrs["modules"].lower().split()) if "modules" in attrs else set(builds)
        if not target or target - builds.keys():
            raise ValueError(f"{path}: missing or unknown build for {key}")
        labels = tuple(label for build, label in builds.items() if build in target)
        beta = attrs.get("beta", "false").strip()
        if beta not in ("true", "false", "0", "1"):
            raise ValueError(f"{path}: invalid beta value for {key}")
        title = cell(attrs["name"])
        if beta in ("true", "1"):
            title += " (Beta)"
            beta_count += 1
        description = cell(" ".join([patch.text or "", info.get("multiplayer", "")]))
        groups.setdefault(labels, []).append(
            f"| {number} | [{title}]({link}) | {attrs['revision']} | {description} | " +
            (f"[Watch]({CLIPS}/{number}-{key.split('.')[-1]}.gif) | " if number in clips else " | " if clips else "") + f"{upstream(info)} |")
    if unknown := extra.keys() - active:
        raise ValueError(f"{meta}: unknown patch IDs {sorted(unknown)}")
    if unknown := clips - {int(patch.attrib["number"]) for patch in manifest.findall("patch")}:
        raise ValueError(f"{meta}: clips for unknown patches {sorted(unknown)}")

    if all_ids.intersection(active | retired.keys()) or all_numbers.intersection(used):
        raise ValueError(f"{path}: patch IDs and numbers must be unique across mods, including retired fixes")
    all_ids.update(active | retired.keys())
    all_numbers.update(used)

    lines = [f"# {name} patches", "", f"[All mods](../../README.md) | [Manifest](patches.xml) | [Signed packs]({FEED})",
             "", "Choose a patch name to read its source. A linked pull request covers the same problem "
             "and may use a different approach. Check the pull request for its current status.", "",
             "Game Hook checks the exact mod build. Each section lists the builds that support those patches.",
             "Check **Mods → " + name + "** in Companion while the game is running to see which patches are active."]
    if beta_count:
        lines.extend(["", "Beta patches are off by default. Turn on each fix you want to test in Companion, then restart Rain World."])
    if manifest.find("patch[@scope='shared']") is not None:
        lines.extend(["", "This pack needs Companion Game Hook 1.4.0 or later. Update Companion and the hook together.",
                      "If a patch shows **Waiting for players**, check who needs it below. Those players must enable the same revision."])
    for labels, rows in groups.items():
        lines.extend(["", "## " + ", ".join(labels), "",
                      f"| # | Patch source | Revision | What it fixes | {'Clip | ' if clips else ''}Related PR |",
                      f"| ---: | --- | ---: | --- | {'--- | ' if clips else ''}--- |", *rows])
    if retired:
        lines.extend(["", "## Retired patches", "", "| # | Patch | Included in | Related PR |",
                      "| ---: | --- | --- | --- |"])
        for item in sorted(retired.values(), key=lambda p: int(p["number"])):
            lines.append(f"| {int(item['number'])} | {cell(item['name'])} | {cell(item['version'])} | {upstream(item)} |")
    location = quote(folder.relative_to(ROOT).as_posix())
    row = f"| [{name}]({location}/README.md) | {len(active) - beta_count} | {beta_count} | {len(retired)} | {', '.join(builds.values())} |"
    return row, "\n".join(lines) + "\n"


def pages():
    rows = []
    all_ids, all_numbers = set(), set()
    for path in sorted((ROOT / "patches").glob("*/patches.xml")):
        row, body = mod_page(path, all_ids, all_numbers)
        rows.append(row)
        yield path.with_name("README.md"), body
    if not rows:
        raise ValueError("No patch manifests found")
    yield ROOT / "README.md", f"""# Rain World patches

[RainWorld Companion]({COMPANION}) downloads signed fixes for enabled Rain World mods.
Companion Game Hook applies them when the game starts. Your Workshop files stay unchanged.

## Browse the source

Choose a mod to see what each patch fixes, who needs it in multiplayer and the related upstream pull requests.

| Mod | Stable | Beta | Retired | Supported builds |
| --- | ---: | ---: | ---: | --- |
{chr(10).join(rows)}

## Check your game

The table describes the source in this repository. The [signed release]({FEED}) contains the packs available for download.
Each mod has its own pack. Companion can update a pack independently of the app and Game Hook.

With the game running, open **Mods** in Companion and select a mod to see its active patches.
Stable fixes are on by default. Turn on each beta fix you want to test, then restart Rain World.

## Build and maintain patches

See [Building and publishing](build/PatchPack/README.md). Run `python3 build/catalogue.py` after changing a manifest or a patch's source location.
Run `python3 build/catalogue.py --check` to check the catalogue without writing files.
"""


def main():
    parser = argparse.ArgumentParser(description="Generate the patch catalogue from the mod manifests.")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    stale = []
    for path, body in list(pages()):
        if args.check:
            if not path.is_file() or path.read_text(encoding="utf-8") != body:
                stale.append(str(path.relative_to(ROOT)))
        else:
            path.write_text(body, encoding="utf-8")
    if stale:
        raise SystemExit(f"Run python3 build/catalogue.py to update {', '.join(stale)}")


if __name__ == "__main__":
    main()
