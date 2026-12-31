"""Offline checks for a Git worktree or an extracted source snapshot."""
import hashlib
import json
import os
import re
import subprocess
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[1]
ASSETS = "LunarArena/Assets/"
PRIVATE = {"LunarArena.md", "PLAN.md"}
PRIVATE_DIRS = ("Docs/audits/", "Docs/releases/", "Docs/internal/")
DENIED = re.compile(
    r"(?i)(?:^|/)(?:\.git|\.vs|\.idea|\.env(?!\.example$)[^/]*|work|outputs|"
    r"Backups|Library|Temp|Logs|UserSettings|obj|node_modules)(?:/|$)"
    r"|\.(?:exe|dll|zip|bundle|pfx|p12|key|pem|keystore|lic|ulf|log|blend\d+)$"
)
SENSITIVE = re.compile(
    rb"(?i)(?:[a-z]:[\\/]+Users[\\/]+[^\\/\s]+|/U[s]ers/[^/\s]+/|/h[o]me/[^/\s]+/|"
    rb"(?:gh[pousr]_|github_pat_)[a-z0-9_]{30,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|"
    rb"https?://[^/\s:@]+:[^/\s@]+@)"
)
EMAIL = re.compile(
    rb"[\w.+-]{1,64}@[\w.-]{1,250}\.[a-zA-Z]{2,}\b"
)
REQUIRED = {"Distribution/Launch-LAN.cmd", "Distribution/Launch-Two-Windows.cmd", "Distribution/LanLauncher.cs",
            "Docs/PLAYING.md", "Tests/compile-test.ps1", "Tests/Capture.ps1", "Tests/Replay-Bombs.txt",
            "Installer/Privacy.cs", "Installer/Privacy.ps1", "Installer/VendorDebug.txt", "Tests/Privacy.ps1",
            "Installer/GameTerms.txt", "Installer/ThirdPartyNotices.txt", "Installer/Terms.ps1",
            "Tests/NoticeInventory.json", "LICENSE", "README.md", "Docs/DEVELOPMENT.md", "Docs/ARCHITECTURE.md", "CHANGELOG.md",
            ".github/CONTRIBUTING.md", "Docs/CODING_STANDARDS.md", ".github/SECURITY.md", "Docs/ROADMAP.md",
            "AGENTS.md", "Docs/RIGHTS.md", "LunarArena/Assets/LunarArena.unity",
            "LunarArena/Packages/manifest.json", "LunarArena/Packages/packages-lock.json",
            "LunarArena/ProjectSettings/ProjectSettings.asset", "Tests/Modules.ps1",
            ".github/workflows/source.yml"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def paths(root):
    if (root / ".git").exists():
        data = subprocess.check_output(
            ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"], cwd=root)
        return {n for n in data.decode().split("\0") if n and (root / n).exists()}
    return {f.relative_to(root).as_posix() for f in root.rglob("*")
            if f.is_file() and "__pycache__" not in f.parts}


def check_path(name):
    require(not name.casefold().startswith("promo/") and name.casefold() not in
            {"start.txt", "distribution/start.txt", "compile-test.ps1"}, f"Obsolete path: {name}")
    folder, separator, _ = name.partition("/")
    if separator and folder != ".github":
        require(re.fullmatch(r"[A-Z][A-Za-z0-9]*", folder), f"Invalid root folder: {folder}")
    p = PurePosixPath(name)
    require(not p.is_absolute() and ".." not in p.parts and ":" not in name
            and "\\" not in name and not DENIED.search(name), f"Forbidden path: {name}")


def check_meta(names, contents):
    seen = {}
    for name in sorted(names):
        if not name.startswith(ASSETS):
            continue
        if not name.endswith(".meta"):
            for part in (PurePosixPath(name), *PurePosixPath(name).parents):
                if str(part) == ASSETS.rstrip("/"):
                    break
                require(str(part) + ".meta" in names, f"Missing metadata: {part}")
            continue
        owner = name[:-5]
        require(owner in names or any(n.startswith(owner + "/") for n in names),
                f"Orphan metadata: {name}")
        match = re.search(rb"(?m)^guid: ([a-f0-9]{32})\r?$", contents(name))
        require(match, f"Invalid GUID: {name}")
        guid = match[1]
        require(guid not in seen, f"Duplicate GUID: {name} and {seen.get(guid)}")
        seen[guid] = name
    return len(seen)


def check_storage_identity(settings):
    # These names determine both the Windows preferences key and the per-user save root.
    for field, expected in (("companyName", "Lunar Arena Project"), ("productName", "Lunar Arena")):
        values = re.findall(r"(?m)^[ \t]*" + field + r":[ \t]*(.*)$", settings)
        require([value.strip() for value in values] == [expected], "Unexpected storage identity: " + field)


def project_version(settings):
    entries = re.findall(r"(?m)^[ \t]*bundleVersion:(.*)$", settings)
    require(len(entries) == 1 and re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", entries[0].strip()),
            "Invalid Unity version field")
    return entries[0].strip()


def check_versions(settings, readme, changes):
    version = project_version(settings)
    require(readme.splitlines()[0] == "# Lunar Arena " + version, "README version mismatch")
    headings = re.findall(r"(?m)^## (\d+\.\d+\.\d+)(?: – [^\r\n]+)?[ \t]*\r?$", changes)
    require(headings and headings[0] == version and len(set(headings)) == len(headings),
            "CHANGELOG version mismatch")
    return version


# Limit the exception to localized declarations and expressions inside game scripts.
# This catches common regressions. Plain ASCII prose still needs a human review.
CZECH = re.compile(r"[\u00e1\u010d\u010f\u00e9\u011b\u00ed\u0148\u00f3\u0159\u0161\u0165\u00fa\u016f\u00fd\u017e]"
                   r"|\b(?:spustit|nainstalovat|aktualizovat|hrac|pripojeni|chybi|novinky|zrusit|nastaveni)\b", re.I)
LOCALIZED = re.compile(r"new Translation<|LocalText\(|\ben\s*\?|(?:Cs|Czech|CzechName|CzechBonuses|"
                       r"LocalTitles|LocalHints|LanHints)\s*=|(?:English|En)\s*:")


def check_language(name, text):
    require(not CZECH.search(name), f"Review public filename: {name}")
    lines = text.splitlines()
    for i, line in enumerate(lines):
        # The detector's own list is test data.
        if name == "Tests/source_check.py" and line.strip().startswith('r"|\\b(?:'):
            continue
        if not CZECH.search(line):
            continue
        if name.startswith(ASSETS + "Scripts/") and name.endswith(".cs"):
            context = line
            if i and lines[i - 1].rstrip().endswith(("(", ":")):
                context = lines[i - 1] + line
            if LOCALIZED.search(context) and '"' in line and not CZECH.search(line.split("//", 1)[-1] if "//" in line else ""):
                continue
        raise ValueError(f"Review English text in {name}:{i + 1}")


def check(root=ROOT, public=False):
    names = paths(root)
    require(not REQUIRED - names, f"Missing files: {sorted(REQUIRED - names)}")
    require(len({n.casefold() for n in names}) == len(names), "Case collision")
    for name in sorted(names):
        check_path(name)
        path = root / name
        require(not path.is_symlink() and path.resolve().is_relative_to(root)
                and path.is_file(), f"Unexpected link: {name}")
        require(path.stat().st_size <= 50 * 1024**2, f"Review large file: {name}")
        if name in PRIVATE or name.startswith(PRIVATE_DIRS):
            require(not public, f"Private document: {name}")
            continue
        data = path.read_bytes()
        require(not SENSITIVE.search(data) and (b"\0" in data or not EMAIL.search(data)), f"Review sensitive content: {name}")
        if path.suffix.lower() in {".md", ".cs", ".py", ".ps1", ".cmd", ".txt", ".yml", ".shader", ".json", ".asmdef", ".manifest", ".asset", ".unity"}:
            check_language(name, data.decode("utf-8-sig"))
        if path.suffix in {".json", ".asmdef"}:
            json.loads(data.decode("utf-8-sig"))
    metas = check_meta(names, lambda name: (root / name).read_bytes())

    def text(name):
        return (root / name).read_text(encoding="utf-8-sig")

    settings = text("LunarArena/ProjectSettings/ProjectSettings.asset")
    check_storage_identity(settings)
    version = check_versions(settings, text("README.md"), text("CHANGELOG.md"))
    require("Docs/RIGHTS.md" in text("README.md"), "Link asset terms from README")
    require(text("LICENSE").startswith("MIT License\n"), "Check license")
    manifest = json.loads(text("LunarArena/Packages/manifest.json"))["dependencies"]
    locked = json.loads(text("LunarArena/Packages/packages-lock.json"))["dependencies"]
    require(not any(n.lower().endswith(("/unitymark.png", "/unitymark.png.meta")) for n in names),
            "Check branding: unexpected Unity mark")
    require("UnityMark" not in text(ASSETS + "Scripts/UI/Menu.cs"), "Unexpected logo reference")
    inventory = json.loads(text("Tests/NoticeInventory.json"))
    require(inventory["packages"] == {p: d["version"] for p, d in locked.items()},
            "Review third-party notices after dependency changes")
    notices = text("Installer/ThirdPartyNotices.txt")
    require(hashlib.sha256(notices.encode()).hexdigest() == inventory["sha256"],
            "Review third-party notice changes")
    for package, expected in manifest.items():
        require(locked[package]["version"] == expected and locked[package]["depth"] == 0,
                f"Package mismatch: {package}")
    print(f"SOURCE OK {version} | {len(names)} files | {metas} GUIDs | {len(manifest)} packages")


if __name__ == "__main__":
    check(public=os.getenv("GITHUB_ACTIONS") == "true" or not (ROOT / ".git").exists())
