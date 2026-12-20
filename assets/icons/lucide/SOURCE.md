# Lucide icons

Imported 2026-11-05 from https://github.com/lucide-icons/lucide . Original SVG geometry is retained except the wifi derivative below. Runtime PNGs are transparent 96px renders of the original 24px paths, tinted by the application; wifi is a local simplified derivative.

| File | Upstream Git blob SHA |
|---|---|
| cable.svg | 26742d2c0471d2d27ea7529ab4c5b708654017b4 |
| wifi.svg | e46d6d32cc10ba91fddfe0fe130109fa3a0c44f0 |
| arrow-right.svg | 433ded3fcc5f7bd2b6a59356c6ffe8eceac6b7e3 |
| house.svg | 10e4097e290fdb2f1f919b264bf4e3095348de7c |
| maximize.svg | f78ca32408d3bfa431f79f9563736d38942f1316 |
| sliders-horizontal.svg | 819f80c1f0cc7fade2088fb776030e348657a486 |
| moon.svg | 3c4bc3110eb5f7d4caababf5da4ad51af1145a5b |
| image.svg | 3241134c018d44660a5af9453925118d7a95dae5 |
| log-out.svg | fe772e6692db987dd1a1c4f6670e8c2d49b20b94 |
| volume-2.svg | 519e6cbd4d2693a38f7db0e396354cc07b9f4e26 |
| gauge.svg | 340b9327e30b8a6f4043349d5c575949c54568a2 |
| panel-bottom.svg | e7cca3d01bd234369227d0f3d71139a91b3bd4b6 |
| rotate-cw.svg | 6795f15767d8ae1b56f669aa7a3fe2e99adae6f1 |
| file-text.svg | 67dc5b9d1a07a1b501ba87d62563b914c059096e |
| info.svg | 2a46eac2b55a1ead226035d1efa8721f6f08bd17 |
| LICENSE | 718bb3f0e44153809972abed31839375804bf652 |

The full upstream ISC/MIT notices are in LICENSE and embedded in the executable. `scripts/render-icons.ps1` reproduces the PNGs using the Windows WPF renderer at build preparation time. WPF is not referenced by the application at runtime.

2026-11-06: wifi.svg removes the innermost arc, moves the dot to y=18.5, and uses a 2.6 stroke. Upstream blob above records the original; ISC/MIT notices retained.

0.9.1 redraws the two arcs around the same center as a solid 3.6-unit dot. Both retain round caps and the 2.6-unit stroke.
