"""Blender output locations and Unity mesh interchange format."""
import json
import os
from pathlib import Path

PROJECT = Path(os.environ.get("LUNAR_EXPORT_ROOT", Path(__file__).resolve().parents[1]))
MODEL_ROOT = PROJECT / "Models"
RESOURCES = PROJECT / "LunarArena" / "Assets" / "Resources"
WORK = PROJECT / "work"


def prepare_output():
    MODEL_ROOT.mkdir(exist_ok=True, parents=True)
    RESOURCES.mkdir(exist_ok=True, parents=True)


def export_json(filename, groups, **extra):
    payload = dict(parts=list(groups.values()), **extra)
    with (RESOURCES / filename).open("w", encoding="utf-8") as stream:
        json.dump(payload, stream, separators=(",", ":"))
