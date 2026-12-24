"""Makes the brand's pictures: the repository's front page's (.github/README.md) and the website's share picture.

    python .github/readme/make.py            the README's SVGs: src/*.svg -> *.svg
    python .github/readme/make.py --share    also the picture a shared link shows: src/site/share.svg ->
                                             Website/img/share.jpg (1200 x 630)
    python .github/readme/make.py --tour     also the tour: tour.gif and tour-still.png, recorded from the website

A picture on GitHub cannot load other files, so the SVGs get their fonts and photos inside them. The sources keep only
placeholders, and the files they stand for stay where they are (one copy): {{font NAME}} is FrontEnd/fonts/NAME,
{{photo NAME X Y}} a small crop of Website/img/NAME around X, Y (0..1, as the site's --pos).

The tour is the website's own (Website/index.html): it plays in slow motion (its timers, its clock and every CSS
animation at RATE), the frames are taken as fast as the browser allows, each with its time in the film, and ffmpeg
plays them back at normal speed. Change the tour on the site, then run this again.

Needs: Python with Playwright (pip install playwright; python -m playwright install chromium) and ffmpeg on PATH.
"""
import base64
import json
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import time

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent.parent
FONTS = REPO / "FrontEnd" / "fonts"
IMAGES = REPO / "Website" / "img"

RATE = 0.25                         # the tour's slow motion: 4 x slower than real
FILM_SECONDS = 29.2                 # 4 scenes x 5.6 s + 6.2 s for the last, and a little rest
VIEW = {"width": 1100, "height": 820}
GIF_WIDTH, GIF_FPS = 960, 15


def ffmpeg(*args):
    exe = shutil.which("ffmpeg") or sys.exit("ffmpeg is not on PATH.")
    subprocess.run([exe, "-v", "error", "-y", *args], check=True)


def data_uri(kind, raw):
    return f"data:{kind};base64,{base64.b64encode(raw).decode()}"


def photo(name, x, y, scratch):
    """A crop of the photo around (x, y), 306 x 230: enough for one letter of the banner at twice its size."""
    out = scratch / f"{name}.{x}.{y}.webp"
    crop = f"crop=w='trunc(ih*0.8*1.33)':h='trunc(ih*0.8)':x='(iw-ow)*{x}':y='(ih-oh)*{y}'"
    ffmpeg("-i", str(IMAGES / name), "-vf", f"{crop},scale=306:230:flags=lanczos", "-c:v", "libwebp", "-quality", "72",
           str(out))
    return data_uri("image/webp", out.read_bytes())


def filled(source, scratch):
    """The source with its fonts and photos put inside it."""
    text = source.read_text(encoding="utf-8")
    text = re.sub(r"\{\{font ([^}]+)\}\}", lambda m: data_uri("font/woff2", (FONTS / m[1]).read_bytes()), text)
    text = re.sub(r"\{\{photo (\S+) (\S+) (\S+)\}\}", lambda m: photo(m[1], m[2], m[3], scratch), text)
    if "{{" in text:
        sys.exit(f"{source.name}: a placeholder is left: {text[text.index('{{'):][:40]}")
    return text


def svgs():
    with tempfile.TemporaryDirectory() as tmp:
        for source in sorted((HERE / "src").glob("*.svg")):
            text = filled(source, pathlib.Path(tmp))
            (HERE / source.name).write_text(text, encoding="utf-8", newline="\n")
            print(f"{source.name}: {len(text.encode()) // 1024} KB")


def share():
    """The share picture, drawn by the browser from its SVG (inline, so the fonts inside it load) as a JPEG."""
    from playwright.sync_api import sync_playwright
    out = IMAGES / "share.jpg"
    with tempfile.TemporaryDirectory() as tmp:
        svg = filled(HERE / "src" / "site" / "share.svg", pathlib.Path(tmp))
        with sync_playwright() as p:
            browser = p.chromium.launch()
            page = browser.new_page(viewport={"width": 1200, "height": 630})
            page.set_content(f'<!doctype html><meta charset="utf-8"><style>html, body {{ margin: 0; }} svg {{ display: block; }}</style>{svg}')
            page.evaluate("document.fonts.ready.then(() => true)")
            page.wait_for_timeout(300)
            page.screenshot(path=str(out), type="jpeg", quality=88)
            browser.close()
    print(f"share.jpg: {out.stat().st_size // 1024} KB")


SLOW = """
(() => {
  const R = %s;
  const realNow = performance.now.bind(performance);
  const t0 = realNow();
  performance.now = () => t0 + (realNow() - t0) * R;
  const realDate = Date.now;
  const d0 = realDate();
  Date.now = () => d0 + (realDate() - d0) * R;
  const st = window.setTimeout.bind(window), si = window.setInterval.bind(window);
  window.setTimeout = (fn, ms = 0, ...a) => st(fn, ms / R, ...a);
  window.setInterval = (fn, ms = 0, ...a) => si(fn, ms / R, ...a);
  const raf = window.requestAnimationFrame.bind(window);
  window.requestAnimationFrame = (cb) => raf((t) => cb(t0 + (t - t0) * R));
})();
""" % RATE


def record(frames):
    """The website's tour as PNG frames, each with its time in the film; the stage (film + steps) only."""
    from playwright.sync_api import sync_playwright
    with sync_playwright() as p:
        browser = p.chromium.launch()
        context = browser.new_context(viewport=VIEW, device_scale_factor=2, reduced_motion="no-preference")
        context.add_init_script(SLOW)
        page = context.new_page()
        errors = []
        page.on("pageerror", lambda e: errors.append(str(e)))
        page.goto((REPO / "Website" / "index.html").as_uri(), wait_until="load")
        page.evaluate("document.fonts.ready.then(() => true)")
        page.evaluate("""() => Promise.all([...document.querySelectorAll('.tour img')].map(i => {
            i.loading = 'eager';
            return i.complete ? 1 : new Promise(r => { i.onload = i.onerror = r; });
        }))""")
        # the stage with square corners: rounded ones would leave white corners on GitHub's dark theme, and a GIF with
        # see-through corners cannot be compressed frame to frame (58 MB instead of 3)
        page.add_style_tag(content=".tour-stage { border-radius: 0 !important; }")
        cdp = context.new_cdp_session(page)
        cdp.send("Animation.enable")
        cdp.send("Animation.setPlaybackRate", {"playbackRate": RATE})
        # the top of the film's track under the header: the page's own script starts the film from its first scene
        page.evaluate("""() => {
            const track = document.querySelector('[data-tour-track]');
            const head = document.querySelector('.top').offsetHeight;
            scrollTo({ top: scrollY + track.getBoundingClientRect().top - head + 2, behavior: 'instant' });
        }""")
        start = time.monotonic()
        time.sleep(0.05)
        box = page.evaluate("""() => { const r = document.querySelector('.tour-stage').getBoundingClientRect();
            return { x: r.left, y: r.top, width: r.width, height: r.height }; }""")
        shots = []
        while not shots or shots[-1][1] <= FILM_SECONDS:
            before = time.monotonic()
            png = page.screenshot(clip=box, animations="allow", caret="initial", scale="device", type="png")
            film = ((before + time.monotonic()) / 2 - start) * RATE
            name = f"f{len(shots):05d}.png"
            (frames / name).write_bytes(png)
            shots.append((name, film))
        browser.close()
    if errors:
        sys.exit(f"The page had errors: {errors}")
    return shots


def tour():
    with tempfile.TemporaryDirectory() as tmp:
        frames = pathlib.Path(tmp)
        shots = record(frames)
        # each frame lasts until the next one's time; the last one stays a little longer before the film loops
        lines = []
        for i, (name, at) in enumerate(shots):
            end = shots[i + 1][1] if i + 1 < len(shots) else at + 1.2
            lines += [f"file '{name}'", f"duration {max(end - (at if i else 0.0), 0.001):.4f}"]
        lines.append(f"file '{shots[-1][0]}'")
        (frames / "list.txt").write_text("\n".join(lines) + "\n")
        palette = ("split[a][b];[a]palettegen=max_colors=256:stats_mode=diff[p];"
                   "[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle")
        ffmpeg("-f", "concat", "-safe", "0", "-i", str(frames / "list.txt"),
               "-vf", f"fps={GIF_FPS},scale={GIF_WIDTH}:-1:flags=lanczos,{palette}", "-loop", "0", str(HERE / "tour.gif"))
        ffmpeg("-i", str(frames / shots[0][0]), "-vf", f"scale={GIF_WIDTH}:-1:flags=lanczos", str(HERE / "tour-still.png"))
    print(f"tour.gif: {len(shots)} frames, {(HERE / 'tour.gif').stat().st_size // 1024} KB; tour-still.png")


if __name__ == "__main__":
    svgs()
    if "--share" in sys.argv:
        share()
    if "--tour" in sys.argv:
        tour()
