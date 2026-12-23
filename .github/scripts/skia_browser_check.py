"""Opens the published SkiaWasm sample and checks that Skia draws, animates and reacts to a press.

    python .github/scripts/skia_browser_check.py http://localhost:8125/ screenshots
The frame rate is printed, not checked: CI machines have no GPU and share their CPU.
"""
import os
import sys
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageChops
from playwright.sync_api import sync_playwright

URL = sys.argv[1]
SHOTS = Path(sys.argv[2])
SHOTS.mkdir(parents=True, exist_ok=True)
failures = []


def check(name, condition, detail=""):
    print(("PASS " if condition else "FAIL ") + name + (f" — {detail}" if detail else ""), flush=True)
    if not condition:
        failures.append(name)



def picture(page):
    """What the user sees. A WebGL canvas cannot be read back after it was shown."""
    box = page.locator("canvas[data-ooui-skia]")
    return Image.open(BytesIO(box.screenshot())).convert("RGB")


def check_renderer(page, name):
    page.locator(f"[data-automation-id='use-{name}']").click()
    page.wait_for_timeout(2500)
    label = page.locator("[data-automation-id='rate']")
    check(f"{name}: this renderer draws", label.inner_text().startswith(name.upper() + ":"), label.inner_text())
    first = picture(page)
    page.wait_for_timeout(500)
    second = picture(page)
    # Not 2:1: a canvas that falls back to its own shape must not pass by chance.
    box = page.locator("canvas[data-ooui-skia]").bounding_box()
    check(f"{name}: the canvas fills the page", box["width"] == 1280 and abs(box["y"] + box["height"] - 900) < 1, str(box))
    check(f"{name}: Skia drew the sprites", len(first.getcolors(1 << 24)) > 20, str(len(first.getcolors(1 << 24))))
    check(f"{name}: the picture moves", ImageChops.difference(first, second).getbbox() is not None)
    page.screenshot(path=SHOTS / f"skia-{name}.png")
    for count in (500, 2000, 5000):
        page.locator(f"[data-automation-id='count-{count}']").click()
        page.wait_for_timeout(3500)
        print("RATE", label.inner_text(), flush=True)
    page.locator("[data-automation-id='count-500']").click()


with sync_playwright() as playwright:
    # No GPU on a CI machine: SwiftShader runs WebGL on the CPU, so the GPU numbers here are far too low.
    browser = playwright.chromium.launch(args=["--enable-unsafe-swiftshader"], executable_path=os.environ.get("CHROME") or None)
    page = browser.new_page(viewport={"width": 1280, "height": 900}, device_scale_factor=1)
    errors = []
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(URL)
    page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
    page.wait_for_timeout(2000)
    check_renderer(page, "gpu")
    check_renderer(page, "cpu")
    check_renderer(page, "gpu")

    # The browser takes the GPU away and gives it back.
    page.evaluate("""() => { const c = document.querySelector('canvas[data-ooui-skia]');
        window.lose = (c.getContext('webgl2') || c.getContext('webgl')).getExtension('WEBGL_lose_context'); lose.loseContext(); }""")
    page.wait_for_timeout(500)
    page.evaluate("lose.restoreContext()")
    page.wait_for_timeout(1500)
    first = picture(page)
    page.wait_for_timeout(500)
    check("gpu: drawing goes on after a lost context", ImageChops.difference(first, picture(page)).getbbox() is not None)
    check("no errors in the console", not errors, " | ".join(errors[:5]))
    browser.close()

sys.exit(1 if failures else 0)
