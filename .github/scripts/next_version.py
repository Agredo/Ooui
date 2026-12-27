"""Decides whether this run publishes something, and with which version.

- A merged pull request publishes the next version: 1.2.3 becomes 1.2.4. The labels "minor" and "major" raise
  that part instead, and "no-release" publishes nothing. Changes to documentation alone publish nothing either.
- Starting the workflow by hand publishes the chosen step.
- A tag such as v1.2.0 publishes exactly that version.
"""
import json
import os
import re
import subprocess

REPOSITORY = os.environ["GITHUB_REPOSITORY"]
STEPS = ("major", "minor", "patch")


def api(path):
    return json.loads(subprocess.run(["gh", "api", f"repos/{REPOSITORY}/{path}"], check=True, capture_output=True, text=True).stdout)


def is_documentation(file):
    return file.endswith(".md") or file.startswith(".github/")


def following(versions, step, first):
    """The version after the highest one, or the first one."""
    if not versions:
        return first
    parts = list(max(versions))
    place = STEPS.index(step)
    parts[place] += 1
    return ".".join(map(str, parts[: place + 1] + [0] * (2 - place)))


def released():
    found = (re.fullmatch(r"refs/tags/v(\d+)\.(\d+)\.(\d+)", ref["ref"]) for ref in api("git/matching-refs/tags/v"))
    return [tuple(map(int, match.groups())) for match in found if match]


def decide(event, ref_type, ref_name, branch, first):
    """Returns the version or None, whether a release has to be created, and the reason."""
    if ref_type == "tag":
        if not re.fullmatch(r"v\d+\.\d+\.\d+", ref_name):
            raise SystemExit(f"::error::'{ref_name}' is not a version such as v1.2.0")
        return ref_name[1:], False, "a tag"
    if ref_name != branch:
        return None, False, "not the main branch"
    versions = released()
    if event == "workflow_dispatch":
        return following(versions, os.environ["STEP"], first), True, "started by hand"

    merged = [pull for pull in api(f"commits/{os.environ['GITHUB_SHA']}/pulls") if pull["merged_at"] and pull["base"]["ref"] == branch]
    if not merged:
        return None, False, "no merged pull request"
    pull = merged[0]
    labels = {label["name"] for label in pull["labels"]}
    if "no-release" in labels:
        return None, False, f"#{pull['number']} has the label no-release"
    if versions and all(is_documentation(file["filename"]) for file in api(f"pulls/{pull['number']}/files?per_page=100")):
        return None, False, f"#{pull['number']} only changes documentation"
    step = next((step for step in STEPS if step in labels), "patch")
    return following(versions, step, first), True, f"#{pull['number']}, {step}"


if __name__ == "__main__":
    version, creates_release, reason = decide(
        os.environ["GITHUB_EVENT_NAME"], os.environ["GITHUB_REF_TYPE"], os.environ["GITHUB_REF_NAME"], os.environ["MAIN"], os.environ["FIRST"])
    print(f"::notice::{'Publishes ' + version if version else 'Publishes nothing'} ({reason})")
    with open(os.environ["GITHUB_OUTPUT"], "a") as output:
        print(f"version={version or ''}", f"release={str(creates_release).lower()}", sep="\n", file=output)
