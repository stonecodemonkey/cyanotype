# Viewport trial

**Not built (2027-01-01).** The browser test (§0) was smooth at every setting, so the cause was in the app or WPF. A trace of the graphics kernel found it: WPF's frame timer (`CompositionTarget.Rendering`) now and then sent two frames for one refresh of the screen and then none for the next one or two, about one hitch in four seconds of scrolling. A viewport would have been paced by the same timer. Scrolling by key is now paced by the screen itself (`ScreenClock`, `DwmFlush`): in 2,306 refreshes traced with nothing over the window, each showed one new picture.

Draft 2, after an agent's review. A trial to answer one question, not a feature. It is built on the branch `slower-zoomed-out`, goes in the user's local install only, and is not merged.

## 0. First, a test without the app

`C:\My\factorio\scroll-test\scroll-test.html`, outside the repo: one finished picture of the Sulfur Miner, moved in a browser by whole screen pixels each frame, 33, 17, 8 or 4. No WPF and nothing drawn again.

- It flickers the same as the app: the jump, or the screen, is the cause, and this trial isn't needed.
- It is clearly smoother at the same jump: the cause is in the app or in WPF, and this trial tells drawing from presentation.

## 1. The question

Scrolling with a held key flickers zoomed out (status bar zoom below 0.5×, 16 px a tile), more so east-west. Is that caused by how the canvas draws, or by the jump between frames itself (17 px at 1,000 px/s and 60 Hz)?

Known so far:

- The canvas describes the whole view again every frame (`OnRender`), culled to blocks of 32×32 tiles; zoomed out that takes 0.1 ms.
- Rendered in software, each step is the last one moved over, pixel for pixel (`--flicker`). No torn frames in 1,486 screen captures (scrolling sideways).
- Frames come every 16.7 ms; WPF shows one late now and then.
- The user saw Factorio jump as well. Steps of whole tiles made no difference the user could see.

What is not ruled out: a fault in how the graphics card draws the shapes afresh each frame, which software rendering would not show.

## 2. The trial

One blueprint, two ways of drawing it, switched with F8 at the same zoom, place and speed:

- **Redrawn:** as now.
- **Viewport:** the whole blueprint is drawn once, kept as a bitmap in video memory, and scrolling only moves it.

The test is **blind**: the status bar says "Drawing 1" or "Drawing 2", and which is which is picked at random at each start. Shift+F8 tells. The user compares first and looks afterwards.

## 3. How

- The view's drawing moves out of `OnRender` into a method that takes the view and the shift, so both ways run the same code.
- Viewport: a `ContainerVisual` child of the canvas with a `TranslateTransform`; in it a `DrawingVisual` holding the whole blueprint (its bounds and a margin) at the current zoom, with a `BitmapCache` (`RenderAtScale` the screen's DPI scale, `SnapsToDevicePixels` on).
- While the zoom stays, `SetView` changes only the transform, on whole screen pixels as now, and does not call `InvalidateVisual`.
- The picture is made again when the zoom, the blueprint or its sprites change, or on F8.
- Microsoft's documentation: a cache is made again only when the element's own content or its `CacheMode` changes; changes to its parents, "such as transforms", don't affect it. So the transform goes on the parent, not on the cached visual. With software rendering a cache is at most 2048×2048. The limit in hardware is `RenderCapability.MaxHardwareTextureSize`; what happens beyond it is not documented, so a picture over it is refused with a message and the canvas stays on the redrawn way.
- Size: of the library's 230 blueprints the widest is 343 tiles. None passes 8,192 px at 12 px a tile; at 24 one does, and the largest takes 45 MB.

- From the review: both ways move by the same fixed whole-pixel step a frame; no whole-tile steps. Highlights, the hand and the frame timings are off in both. F8 makes the picture again and pauses equally in both; zooming is locked. "Drawing 1/2" has its own place in the status bar. In viewport `OnRender` draws only the background. The canvas's offset in the window is made whole pixels first, and the picture starts on one, on an opaque background. Hit testing is off on the picture.

## 4. Left out of the trial

Nothing in hand, highlights, selection boxes and edits are not kept up with while the viewport is on; an edit makes the picture again. The grid (16 px a tile and up) ends at the picture's edge. Preview panes and building windows stay as they are.

## 5. Checks before the user gets it

1. At rest, screen captures of both ways at 5.12 and 12 px a tile are the same, or the differences are described.
2. While scrolling, the trial's own count shows that `OnRender` does not run and the picture is not made again.
3. Screen captures while scrolling, both ways: the step per frame is the same, and late frames are counted as shown, not as WPF reports them.
4. All tests pass.

## 6. What the answer means

- **The same:** the drawing is cleared, though not how WPF presents its frames, which both ways share. The trial comes out; what is left is slower scrolling, less detail while moving, or a faster screen.
- **The viewport is better:** a spec for a real one follows: layers for the hand and highlights, several pictures for a big blueprint, what to show while a new zoom's picture is being made.
