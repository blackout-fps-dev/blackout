# previs — look at a cutscene without Unity

No agent has the editor, so this renders a cutscene JSON frame by frame through headless Chrome and
the same camera grammar as `CutscenePlayer.RunShot` (moves, smoothstep, fov, handheld, shake, slow-mo).
It is a **previs**: a blocking and timing check, not a capture from the phone. The in-engine capture
pass is still the thing that ships.

```
npm i three@0.160.0 puppeteer-core@21.11.0
python3 -m http.server 8765 --bind 127.0.0.1      # from the repo's parent folder
SCENE=http://127.0.0.1:8765/previs/tape.html OUT=/tmp/frames node render.mjs
ffmpeg -framerate 30 -i /tmp/frames/%05d.png -c:v libx264 -pix_fmt yuv420p out.mp4
```

`scene.html` is the Ostervik elevated line (`nf_m1_open.json`), `tape.html` is the interrogation room
(`nf_frame_tape_01.json`). Both fetch the cutscene JSON from the repo and the campaign script from
`/previs/stages.json` (copy `Assets/Resources/Story/stages.json` next to them), so the lines you see
are the lines the game will say.
