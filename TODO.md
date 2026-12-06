# todo

## issue #1: check the fix once it is built

fixed 2026-12-06, not compiled yet: on video types the room around the badge (and a tile's corners)
is laid over explorer's background (`make_thumbnail` in engine/src/decoder.cpp). to check: a badged
.mkv in a light and a dark explorer, before and after f5, shows no frame.

measured that day on windows 11 with a test thumbnail provider registered under HKCU, read
back through IThumbnailCache with WTS_INCACHEONLY and by parsing thumbcache_*.db:

- for `PerceivedType=video` windows asks the provider for 1280 px, stores 256 and 768 px as jpeg
  and 96 and 32 px flagged without alpha: transparent pixels come back as `0xff000000`.
- the same bitmap for `PerceivedType=audio`, `image` or none is asked for at 256 px and stored as
  png with alpha.
- no effect, each tested: `Treatment` and `ThumbnailCutoff` per extension and per user on the
  video type, top-down or bottom-up rows, bitmap size 256 to 1280, `WTSAT_UNKNOWN`.
- near-transparent pixels do not help: `0x01010101` turns black, `0x01ffffff` turns solid white.
- explorer's dark item background is #191919 (measured); light #ffffff is assumed, not measured.

## audit findings 2026-12-06, not fixed yet

1 to 14 (crafted files, registration, installer) were fixed on 2026-12-06 but not compiled yet: no
msvc toolchain on the machine they were written on (2026-12-06). build and run them before a release.

still open:

- heif/avif grid tiles are scaled at their decoded size before clipping (decoder.cpp, grid_image):
  a 64 px grid with a 16384 px tile builds a picture of up to kMaxPixels for a 64 px corner.
  fix: reject tiles whose scaled size is far past the canvas.
- `duration * percent / 100` can overflow on a crafted duration (decoder.cpp, seek_to_percent).
  fix: `av_rescale(duration, percent, 100)`.
- `probe_streams` (engine/src/media_input.cpp) caps only the streams known before probing: in flv
  and mpeg program streams the streams appear while probing and keep ffmpeg's own pixel limit, so a
  crafted h.264 header there can still allocate hundreds of MB. fix: read packets until the stream
  count settles (`AVFMTCTX_NOHEADER`), then probe.
- the uninstaller and the post-install cleanup act on the elevating account's HKCU
  (installer/skyggn.iss), not the signed-in user's when an admin typed their password.

nice to have (lean):

15. dead code in app/Services/Engine.cs: `EffectiveHandler`, its p/invoke and `HResult32`.
16. damage.cpp:20 has its own crc-32 while zlib is linked.
17. `engine_module()` lives in ffmpeg_loader.h, so five files include the ffmpeg loader for it;
    `wil::GetModuleInstanceHandle()` does the same.
18. pdf.cpp waits on its async calls by hand; `wil::wait_for_completion_or_timeout_nothrow`
    covers it.
19. registration.cpp `read_string` and `system_entry` are the same registry read.
20. decoder setup and the one-packet decode exist two and three times in decoder.cpp.
21. readme: `shell-thumb` lacks `[--cached]`, the details table lacks `.mjpg`.
