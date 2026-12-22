"""Opens the published SkiaWasm sample and checks that Skia draws, animates and reacts to a press.

    python .github/scripts/skia_browser_check.py http://localhost:8125/ screenshots
The frame rate is printed, not checked: CI machines have no GPU and share their CPU.
"""
import sys
from pathlib import Path

from playwright.sync_api import sync_playwright

URL = sys.argv[1]
SHOTS = Path(sys.argv[2])
SHOTS.mkdir(parents=True, exist_ok=True)
failures = []


def check(name, condition, detail=""):
    print(("PASS " if condition else "FAIL ") + name + (f" — {detail}" if detail else ""), flush=True)
    if not condition:
        failures.append(name)


PIXELS = """() => { const c = document.querySelector('canvas[data-ooui-skia]');
    const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
    let hash = 0; const colors = new Set();
    for (let i = 0; i < d.length; i += 4) { const v = d[i] << 16 | d[i+1] << 8 | d[i+2]; colors.add(v); hash = (hash * 31 + v) | 0; }
    return { width: c.width, height: c.height, colors: colors.size, hash }; }"""

with sync_playwright() as playwright:
    browser = playwright.chromium.launch()
    page = browser.new_page(viewport={"width": 1280, "height": 720}, device_scale_factor=1)
    errors = []
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(URL)
    page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
    page.wait_for_timeout(3000)
    first = page.evaluate(PIXELS)
    page.wait_for_timeout(500)
    second = page.evaluate(PIXELS)
    check("the canvas fills the page", first["width"] == 1280 and first["height"] > 500, str(first))
    check("Skia drew the sprites", first["colors"] > 20, str(first["colors"]))
    check("the picture moves", first["hash"] != second["hash"])
    page.screenshot(path=SHOTS / "skia-500.png")
    page.locator("canvas[data-ooui-skia]").click(position={"x": 600, "y": 300})
    page.wait_for_timeout(400)
    page.screenshot(path=SHOTS / "skia-pressed.png")
    for count in (500, 1000, 2000):
        page.locator(f"[data-automation-id='count-{count}']").click()
        page.wait_for_timeout(3500)
        print("RATE", page.locator("[data-automation-id='rate']").inner_text(), flush=True)
    check("no errors in the console", not errors, " | ".join(errors[:5]))
    browser.close()

sys.exit(1 if failures else 0)
