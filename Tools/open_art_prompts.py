"""List the open entries of Docs/AI/GRAPHICS_ASSET_PROMPTS.md as JSON, one object per target file.

An entry is open when a target file is missing on disk or its **Status:** says NOT DELIVERED or
STAND-IN. Each object carries the register prompt and `gemini_prompt`, the same prompt adapted for
Gemini (which cannot output alpha and paints a fake checkerboard instead): "transparent" becomes a
flat magenta background that Tools/cutout_background.py keys out, plus the canvas size spelled out.

    python Tools/open_art_prompts.py                 # every open target
    python Tools/open_art_prompts.py 128-132 119     # only these asset ids (ranges allowed)
    python Tools/open_art_prompts.py --all 120       # also list delivered ones
    python Tools/open_art_prompts.py --self-test
"""
import json
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REGISTER = ROOT / "Docs" / "AI" / "GRAPHICS_ASSET_PROMPTS.md"

HEADING = re.compile(r"^(#{2,4})\s+(.*)$")
ASSET_HEADING = re.compile(r"^#{3,4}\s+Assets?\s+(\d+[a-z]?)(?:\s*-\s*(\d+))?\s*[-:]\s*(.*)$")
PATH = re.compile(r"Assets/[\w/.\-]+?\.(?:png|jpg)")
SIZE = re.compile(r"(\d{3,4})\s*[x×]\s*(\d{3,4})")
OPEN_STATUS = re.compile(r"NOT DELIVERED|STAND-IN")
RETIRED_STATUS = re.compile(r"^(DELETED|SUPERSEDED)")
NEEDS_CODE = re.compile(r"code to follow|not wired", re.I)
STAGE_LABEL = re.compile(r"Stage\s+(\d+)\s*:\s*")

MAGENTA = ("Background: a perfectly flat, solid pure magenta (#FF00FF) background filling everything "
           "around the subject, no checkerboard, no transparency pattern, no gradient, no shadow on the "
           "background; use no magenta or pink inside the subject.")


def expand_targets(line):
    """`a1.png ... a5.png` lists a numbered range; every other path is taken as written."""
    paths = PATH.findall(line)
    tail = re.search(r"\.\.\.\s*`?([\w.\-]+\.(?:png|jpg))", line)
    if len(paths) == 1 and tail:  # `dir/a1.png ... a5.png`: the end names only the file
        paths.append(paths[0].rsplit("/", 1)[0] + "/" + tail.group(1))
    if len(paths) == 2 and "..." in line:
        a, b = paths
        ma, mb = re.search(r"(\d+)(\D*)$", a), re.search(r"(\d+)(\D*)$", b)
        prefix_a = a[:ma.start(1)]
        if ma and mb and prefix_a == b[:mb.start(1)] and ma.group(2) == mb.group(2):
            return [f"{prefix_a}{n}{ma.group(2)}" for n in range(int(ma.group(1)), int(mb.group(1)) + 1)]
    return paths


def variant_prompt(prompt, paragraphs, index, count):
    """Prompt for target `index` of `count`: one paragraph per target, or one option of a
    `[Stage 1: ... / Stage 2: ...]` bracket."""
    if count > 1 and len(paragraphs) == count:
        text = paragraphs[index]
    else:
        bracket = re.search(r"\[(Stage\s+1\s*:.*?)\]", prompt, re.S)
        if not bracket or count < 2:
            return prompt
        options = re.split(r"\s*/\s*(?=Stage\s+\d+\s*:)", bracket.group(1))
        if len(options) != count:
            return prompt
        text = prompt[:bracket.start()] + options[index] + prompt[bracket.end():]
    # The register's split-up prompts still carry bracket and slash remnants.
    text = STAGE_LABEL.sub("", text.replace("[", "").replace("]", ""))
    text = re.sub(r"(^|\n|:\s*)/\s*", r"\1", text)
    return re.sub(r"[ \t]+", " ", text).strip()


GEMINI_RATIOS = {"1:1": 1.0, "9:16": 9 / 16, "3:4": 3 / 4, "4:3": 4 / 3, "16:9": 16 / 9}


def gemini_aspect(size):
    """The closest choice in Gemini's Aspect ratio menu; cutout_background.py crops or pads the rest."""
    if not size:
        return None
    ratio = size[0] / size[1]
    return min(GEMINI_RATIOS, key=lambda k: abs(math.log(GEMINI_RATIOS[k] / ratio)))


def adapt_for_gemini(prompt, size):
    transparent = re.search(r"transparent", prompt, re.I) is not None
    text = prompt
    if transparent:
        text = re.sub(r",?\s*transparent (background|around it)", "", text, flags=re.I)
        text = re.sub(r"transparent\s+(\d{3,4}\s*[x×]\s*\d{3,4}\s+)?canvas", r"\1canvas", text, flags=re.I)
        text = re.sub(r"\btransparent\b\s*", "", text, flags=re.I)
        text = text.rstrip() + " " + MAGENTA
    if size:
        w, h = size
        g = math.gcd(w, h)
        shape = "square" if w == h else ("portrait (taller than wide)" if h > w else "landscape (wider than tall)")
        text += f" Output one single image, {shape}, aspect ratio {w // g}:{h // g} ({w} x {h} pixels)."
    # The lead-in routes the chat to image generation instead of a text answer.
    return "Generate an image. " + re.sub(r"\s+", " ", text).strip(), transparent


def parse(text):
    entries, current = [], None
    for line in text.splitlines():
        heading = HEADING.match(line)
        if heading:
            m = ASSET_HEADING.match(line)
            current = {"id": m.group(1) if m else None, "id_end": m.group(2) if m else None,
                       "title": m.group(3).strip() if m else heading.group(2), "lines": []}
            if m:
                entries.append(current)
            continue
        if current is not None:
            current["lines"].append(line)
    return [e for e in (read_entry(e) for e in entries) if e]


def read_entry(entry):
    lines = entry["lines"]
    target_line = next((l for l in lines if re.match(r"^Targets?:", l)), None)
    if target_line is None:
        return None
    status, prompt_start = "", None
    for i, line in enumerate(lines):
        if line.startswith("**Status:**"):
            block = [line]
            for nxt in lines[i + 1:]:
                if not nxt.strip():
                    break
                block.append(nxt)
            status = " ".join(block).replace("**Status:**", "").strip()
        if prompt_start is None and re.match(r"^(Edit )?[Pp]rompt\b.*:\s*$", line.strip()):
            prompt_start = i + 1
    body = lines[prompt_start:] if prompt_start is not None else []
    paragraphs = [re.sub(r"\s+", " ", p).strip() for p in "\n".join(body).split("\n\n") if p.strip()]
    paragraphs = [p for p in paragraphs if p != "---"]
    prompt = "\n\n".join(paragraphs)
    size_match = SIZE.search(target_line) or SIZE.search(prompt) or SIZE.search(status)
    return {"id": entry["id"], "id_end": entry["id_end"], "title": entry["title"],
            "targets": expand_targets(target_line), "status": status, "prompt": prompt,
            "paragraphs": paragraphs,
            "size": [int(size_match.group(1)), int(size_match.group(2))] if size_match else None}


def asset_number(asset_id):
    return int(re.match(r"\d+", asset_id).group())


def wanted(asset_id, selectors):
    """`asset_id` is one target's id ("129", "08b"); a selector is an id or a numeric range."""
    if not selectors:
        return True
    for sel in selectors:
        if sel == asset_id:
            return True
        m = re.fullmatch(r"(\d+)(?:-(\d+))?", sel)
        if m and asset_id.isdigit() and int(m.group(1)) <= int(asset_id) <= int(m.group(2) or m.group(1)):
            return True
    return False


def open_targets(entries, selectors, include_all=False):
    out = []
    for e in entries:
        count = len(e["targets"])
        for i, target in enumerate(e["targets"]):
            asset_id = str(asset_number(e["id"]) + i) if e["id_end"] else e["id"]
            exists = (ROOT / target).exists()
            if not wanted(asset_id, selectors):
                continue
            if not include_all and (RETIRED_STATUS.match(e["status"]) or (exists and not OPEN_STATUS.search(e["status"]))):
                continue
            prompt = variant_prompt(e["prompt"], e["paragraphs"], i, count)
            gemini, transparent = adapt_for_gemini(prompt, e["size"])
            out.append({
                "asset": asset_id,
                "entry": e["id"] + (f"-{e['id_end']}" if e["id_end"] else ""),
                "title": e["title"], "target": target, "exists": exists,
                "size": e["size"], "gemini_aspect": gemini_aspect(e["size"]), "transparent": transparent,
                "needs_code": bool(NEEDS_CODE.search(e["status"])),
                "status": e["status"], "prompt": prompt, "gemini_prompt": gemini})
    return out


def self_test():
    sample = """### Assets 128-129 - Panels

Targets: Assets/Art/x/stage1_side_panel.png ... stage2_side_panel.png

**Status:** NOT DELIVERED, not wired.
code to follow with the delivery.

Prompt (one per stage, swap the bracket):

A strip 1024 x 2048 in [Stage 1: a foundry /
Stage 2: reactor depths]. No text.

### Asset 7 - Frame

Target: Assets/Art/y/frame.png

**Status:** DELIVERED and wired.

Prompt:

A frame on a 1024 x 1024 transparent canvas, no text. Transparent background, no icon.
"""
    entries = parse(sample)
    assert [e["id"] for e in entries] == ["128", "7"], entries
    assert entries[0]["targets"] == ["Assets/Art/x/stage1_side_panel.png", "Assets/Art/x/stage2_side_panel.png"]
    rows = open_targets(entries, ["129"])
    assert len(rows) == 1 and rows[0]["asset"] == "129" and rows[0]["needs_code"], rows
    assert "reactor depths" in rows[0]["prompt"] and "foundry" not in rows[0]["prompt"], rows[0]["prompt"]
    assert not rows[0]["transparent"] and "portrait" in rows[0]["gemini_prompt"]
    assert rows[0]["gemini_aspect"] == "9:16" and gemini_aspect([1024, 320]) == "16:9" and gemini_aspect([453, 553]) == "3:4"
    frame = open_targets(entries, ["7"])  # missing on disk, so open despite DELIVERED
    assert frame and frame[0]["transparent"] and "transparent" not in frame[0]["gemini_prompt"].lower()
    assert "#FF00FF" in frame[0]["gemini_prompt"] and "square" in frame[0]["gemini_prompt"]
    print("self-test ok")


if __name__ == "__main__":
    args = sys.argv[1:]
    if "--self-test" in args:
        self_test()
        sys.exit(0)
    include_all = "--all" in args
    selectors = [a for a in args if not a.startswith("--")]
    rows = open_targets(parse(REGISTER.read_text(encoding="utf-8")), selectors, include_all)
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(rows, indent=2, ensure_ascii=False))
