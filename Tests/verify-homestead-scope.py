"""Check the RuStore-only source and asset boundary from the repository root.

This is a static comparison, not an invocation of another build target.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess


def git(*args):
    return subprocess.check_output(["git", "-c", "core.safecrlf=false", *args]).decode("utf-8-sig", "surrogateescape")


def filtered(raw, symbols):
    """Evaluate only the limited #if syntax used in the touched files."""
    conditions, active = [], True
    body = []
    for original in raw.splitlines():
        line = original.strip()
        if line.startswith("#if "):
            parts = line[4:].split(" && ")
            if not all(re.fullmatch(r"!?[A-Z0-9_]+", p) for p in parts):
                raise ValueError(line)
            match = all((p.lstrip("!") in symbols) != p.startswith("!") for p in parts)
            conditions.append((active, match))
            active = active and match
        elif line == "#else":
            parent, match = conditions[-1]
            active = parent and not match
        elif line.startswith("#elif"):
            raise ValueError(line)
        elif line.startswith("#endif"):
            active, _ = conditions.pop()
        elif active and line:
            body.append(line)
    if conditions:
        raise ValueError("Mismatched preprocessor directives")
    return body


def verify(base, qa_base=None):
    paths = ["Assets", "ProjectSettings", "Packages"]
    changes = git("diff", "--name-status", base, "--", *paths).splitlines()
    unknown = git("ls-files", "--others", "--exclude-standard", "--", *paths).splitlines()
    if unknown:
        raise ValueError(unknown)
    added, shared, qa_only = [], [], []
    production = {"UNITY_ANDROID", "LAST_SOLDIER_RUSTORE"}
    for entry in changes:
        status, file = entry.split("\t")
        if not file.startswith("Assets/Scripts/") or status not in ("M", "A"):
            raise ValueError(entry)
        if status == "A" and file.endswith(".cs.meta") and "A\t" + file[:-5] in changes:
            continue
        if not file.endswith(".cs"):
            raise ValueError(entry)
        current = Path(file).read_text("utf-8-sig", errors="surrogateescape")
        if status == "A":
            if not file.startswith("Assets/Scripts/RuStore/") or "A\t" + file + ".meta" not in changes:
                raise ValueError(entry)
            added.append(file)
            old = ""
        else:
            shared.append(file)
            old = git("show", base + ":" + file)
        for symbols in (set(), {"UNITY_ANDROID"}, {"LAST_SOLDIER_RUSTORE"}):
            before, after = filtered(old, symbols), filtered(current, symbols)
            if file == "Assets/Scripts/Ui/MobileControls.cs":
                # A standalone block around the existing merchant/chest label code
                # scopes the Android-specific else arm. Ignore precisely that pair.
                first = next(i for i, line in enumerate(before) if line.startswith("interactButton.gameObject.SetActive(editing ||"))
                end = before.index("}", first) + 1
                before = before[:first] + ["{"] + before[first:end] + ["}"] + before[end:]
            if before != after:
                raise ValueError(("Non-target difference", sorted(symbols), file))
        release = "\n".join(filtered(current, production))
        if file.endswith(".Qa.cs"):
            if release or not filtered(current, production | {"LAST_SOLDIER_RUSTORE_QA"}):
                raise ValueError(("QA controls must be exclusive to the QA profile", file))
            qa_only.append(file)
        elif not release or re.search(r"\b(?:TestClock|TestZone|BlockRouteForTests|Qa\w+|SaveForTests)\b", release):
            raise ValueError(("Check release directives", file))
    if not added or not shared:
        raise ValueError("Wrong baseline")
    result = dict(result="PASS", base=git("rev-parse", base).strip(), newRuStoreSources=added,
                sharedScripts=shared, checkedProfiles=["neither", "Android only", "RuStore symbol only"],
                note="Static source comparison. Ignore blank lines, indentation and one enclosing pair of braces in MobileControls.")
    if qa_only:
        result["qaOnly"] = qa_only
    if qa_base:
        compared = []
        for entry in git("diff", "--name-status", qa_base, "--", *paths).splitlines():
            status, file = entry.split("\t")
            if file.endswith(".meta") and file[:-5] in qa_only and status == "A":
                continue
            if file not in added + shared or status not in ("M", "A"):
                raise ValueError(("Unexpected change since release candidate", entry))
            before = git("show", qa_base + ":" + file) if status == "M" else ""
            after = Path(file).read_text("utf-8-sig", errors="surrogateescape")
            if filtered(before, production) != filtered(after, production):
                raise ValueError(("QA changes altered release code", file))
            compared.append(file)
        if not compared or not qa_only:
            raise ValueError("Missing QA source comparison")
        result["qaBaseline"] = git("rev-parse", qa_base).strip()
        result["releaseUnchanged"] = compared
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("base", help="RuStore working candidate before the homestead feature")
    parser.add_argument("--qa-base", help="Compare the regular Android profile with the commit used for the release APK")
    args = parser.parse_args()
    print(json.dumps(verify(args.base, args.qa_base), indent=2))
