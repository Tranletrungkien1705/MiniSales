// Noon on the main straight: one car per selling stage, its door number is the real count, the order on the road is the order of the stages.
// data: { cars: [{ type, color, count, label }] } (up to six, the last one leads and is nearest to a sale)
import {
  BoxGeometry, CylinderGeometry, DoubleSide, Group, IcosahedronGeometry, InstancedMesh, Mesh, MeshBasicMaterial, MeshStandardMaterial, Object3D, PlaneGeometry, Color, SphereGeometry, Sprite, SpriteMaterial,
} from 'three';
import { clamp, noise, normalsOf, paint, pixels, rnd } from './stage.js';
import { car, forgetCars } from './car.js';

const LOOP = 132; // metres of scenery before it repeats
const PLACE = [[-11.6, -2.7], [-6, 2.9], [-2.6, -2.9], [1.6, 2.5], [6.4, -2.6], [10.9, 2.2]]; // x along the road, z across
const wrap = (x) => ((((x + LOOP / 2) % LOOP) + LOOP) % LOOP) - LOOP / 2;

export function build({ scene, camera, gl, key, redraw }) {
  forgetCars(); gl.toneMappingExposure = 1.02; scene.environmentIntensity = 0.62; const track = new Group(); scene.add(track);
  key.color.set('#fff3dc'); key.intensity = 3.4; key.position.set(-6, 22, 9); Object.assign(key.shadow.camera, { left: -20, right: 20, top: 16, bottom: -16 });
  const S = 512; const soft = noise(S, 6, 5); const fine = noise(S, 110, 2); const o = new Object3D(); const c = new Color();
  const put = (geo, mat, parent = track, cast = true) => { const m = new Mesh(geo, mat); m.castShadow = cast; m.receiveShadow = true; parent.add(m); return m; };
  const flat = (w, d) => new PlaneGeometry(w, d).rotateX(-Math.PI / 2);

  /* road: grey asphalt, two dark lines of rubber where everybody brakes */
  const tar = pixels(S, (i, x, y) => { const rubber = Math.exp(-(((y - 170) / 34) ** 2)) + Math.exp(-(((y - 350) / 40) ** 2)); const k = 0.78 + soft[i] * 0.34 + (fine[i] - 0.5) * 0.5 - rubber * 0.2; return [112 * k, 109 * k, 108 * k]; }, { repeat: [11, 1] });
  const road = put(flat(LOOP, 12.4), new MeshStandardMaterial({ map: tar, roughness: 0.86, normalMap: normalsOf(fine, S, 0.6, { repeat: [11, 1] }) }), track, false);
  const white = new MeshStandardMaterial({ color: '#f4f1ea', roughness: 0.7 }); for (const z of [-5.75, 5.75]) put(flat(LOOP, 0.16).translate(0, 0.012, z), white, track, false);
  const kerbMap = paint(256, 32, (g) => { for (let i = 0; i < 4; i++) { g.fillStyle = i % 2 ? '#f3eee6' : '#c03a2b'; g.fillRect(i * 64, 0, 64, 32); } for (let i = 0; i < 260; i++) { g.fillStyle = `rgba(40,30,26,${rnd() * 0.16})`; g.fillRect(rnd() * 256, rnd() * 32, 5 + rnd() * 16, 1); } }, { repeat: [LOOP / 8, 1] });
  const kerb = new MeshStandardMaterial({ map: kerbMap, roughness: 0.6 }); for (const z of [-6.65, 6.65]) put(new BoxGeometry(LOOP, 0.09, 1.2).translate(0, 0.03, z), kerb, track, false);
  const turf = pixels(S, (i, x) => { const mow = (x >> 7) % 2 ? 1 : 0.86; const k = mow * (0.62 + soft[i] * 0.5 + (fine[i] - 0.5) * 0.7); return [104 * k, 138 * k, 58 * k]; }, { repeat: [11, 2] });
  const grass = new MeshStandardMaterial({ map: turf, roughness: 1 }); put(flat(LOOP, 34).translate(0, -0.03, -24), grass, track, false); put(flat(LOOP, 14).translate(0, -0.03, 14), grass, track, false);
  const gravel = pixels(S, (i) => { const k = 0.7 + fine[i] * 0.6; return [206 * k, 178 * k, 136 * k]; }, { repeat: [30, 1] }); const trap = new MeshStandardMaterial({ map: gravel, roughness: 1 }); put(flat(LOOP, 3.2).translate(0, -0.01, -8.8), trap, track, false);

  /* everything beside the road slides past and comes back */
  const slide = []; const at = (x) => { const g = new Group(); track.add(g); slide.push([g, x]); return g; };
  const steel = new MeshStandardMaterial({ color: '#b9bec2', metalness: 0.8, roughness: 0.4 }); const dark = new MeshStandardMaterial({ color: '#2d2f33', roughness: 0.6 }); const concrete = new MeshStandardMaterial({ color: '#d8d2c6', roughness: 0.9 }); const red = new MeshStandardMaterial({ color: '#a8372e', roughness: 0.5, side: DoubleSide }); const cream = new MeshStandardMaterial({ color: '#f6efe2', roughness: 0.6, side: DoubleSide });

  // tyre wall with a painted top row, and the fence above it
  const TY = 330; const tyres = new InstancedMesh(new CylinderGeometry(0.31, 0.31, 0.24, 14), new MeshStandardMaterial({ roughness: 0.9 }), TY * 3); tyres.castShadow = tyres.receiveShadow = true; track.add(tyres);
  const tyreAt = Array.from({ length: TY }, (_, i) => (i / TY - 0.5) * LOOP); tyreAt.forEach((_, i) => { for (let r = 0; r < 3; r++) tyres.setColorAt(i * 3 + r, c.set(r === 2 ? (Math.floor(i / 6) % 2 ? '#f0ebe1' : '#b43a2d') : '#26272a')); });
  const POSTS = 44; const posts = new InstancedMesh(new CylinderGeometry(0.035, 0.035, 2.6, 8).translate(0, 1.3, 0), steel, POSTS); track.add(posts);
  const net = paint(64, 64, (g) => { g.strokeStyle = 'rgba(214,220,224,.8)'; g.lineWidth = 2; g.beginPath(); g.moveTo(0, 0); g.lineTo(64, 64); g.moveTo(64, 0); g.lineTo(0, 64); g.stroke(); }, { repeat: [LOOP * 2.4, 5] }); const fence = new Mesh(new PlaneGeometry(LOOP, 1.9).translate(0, 1.65, -11.1), new MeshBasicMaterial({ map: net, transparent: true, opacity: 0.45, depthWrite: false })); track.add(fence);
  const RAIL = 34; const railPosts = new InstancedMesh(new BoxGeometry(0.1, 0.5, 0.12).translate(0, 0.25, 0), steel, RAIL); track.add(railPosts); put(new BoxGeometry(LOOP, 0.2, 0.06).translate(0, 0.42, 9.3), steel);

  // two stands full of people
  const crowd = []; const HUE = ['#c8452f', '#e9dcc4', '#2f5d86', '#f2b33d', '#5d6b52', '#e7e4de', '#91342a', '#3d3f45'];
  for (const [x, w] of [[8, 34], [-40, 26]]) {
    const g = at(x); const rows = 7; for (let r = 0; r < rows; r++) put(new BoxGeometry(w, 0.62, 1.1).translate(0, 0.5 + r * 0.56, -14.6 - r * 1.05), concrete, g);
    put(new BoxGeometry(w, 1.5, 0.14).translate(0, 0.75, -13.95), red, g); put(new BoxGeometry(w + 0.1, 0.12, 0.22).translate(0, 1.53, -13.95), cream, g);
    for (let i = 0; i <= 4; i++) { const px = (i / 4 - 0.5) * (w - 1); put(new CylinderGeometry(0.11, 0.13, 8.2, 12).translate(px, 4.1, -21.9), steel, g); const arm = put(new BoxGeometry(0.16, 0.26, 9.6).translate(0, 0, 0), steel, g); arm.position.set(px, 7.95, -17.4); arm.rotation.x = 0.09; }
    for (let i = 0; i < 9; i++) { const leaf = put(new BoxGeometry(w / 9, 0.09, 9.8), i % 2 ? cream : red, g); leaf.position.set(((i + 0.5) / 9 - 0.5) * w, 8.12, -17.3); leaf.rotation.x = 0.09; }
    const n = Math.floor(w / 0.62) * rows; const seat = []; for (let r = 0; r < rows; r++) for (let k = 0; k < Math.floor(w / 0.62); k++) if (rnd() > 0.13) seat.push([(k + 0.5) * 0.62 - w / 2 + (rnd() - 0.5) * 0.14, 0.82 + r * 0.56, -14.5 - r * 1.05, rnd() * 7]);
    const bodies = new InstancedMesh(new CylinderGeometry(0.15, 0.2, 0.52, 8).translate(0, 0.26, 0), new MeshStandardMaterial({ roughness: 0.9 }), n); const heads = new InstancedMesh(new SphereGeometry(0.13, 10, 8).translate(0, 0.64, 0), new MeshStandardMaterial({ roughness: 0.8 }), n); bodies.count = heads.count = seat.length;
    seat.forEach((_, i) => { bodies.setColorAt(i, c.set(HUE[Math.floor(rnd() * HUE.length)])); heads.setColorAt(i, c.set(['#e2b18d', '#c98f67', '#f0c8a6', '#8e2f26', '#f4efe6'][Math.floor(rnd() * 5)])); }); g.add(bodies, heads); crowd.push({ bodies, heads, seat, g });
  }

  // trees behind the grass
  const trunk = new MeshStandardMaterial({ color: '#6b5140', roughness: 1 }); const TREES = 46; const TUFT = 22; const leaves = new InstancedMesh(new IcosahedronGeometry(1, 1), new MeshStandardMaterial({ roughness: 1, flatShading: true }), TREES * TUFT); const stems = new InstancedMesh(new CylinderGeometry(0.12, 0.17, 2.2, 7).translate(0, 1.1, 0), trunk, TREES); leaves.castShadow = true; track.add(leaves, stems);
  const treeAt = Array.from({ length: TREES }, (_, i) => ({ x: (i / TREES - 0.5) * LOOP + rnd() * 2, z: -28 - rnd() * 8, s: 1.3 + rnd() * 1.1, sway: rnd() * 7, tuft: Array.from({ length: TUFT }, () => { const a = rnd() * 7; const u = rnd() * 2 - 1; const r = Math.sqrt(1 - u * u) * (0.55 + rnd() * 0.45); return [Math.cos(a) * r * 1.15, 2.35 + u * 1.1, Math.sin(a) * r * 1.1, 0.28 + rnd() * 0.28]; }) })); treeAt.forEach((_, i) => { for (let k = 0; k < TUFT; k++) leaves.setColorAt(i * TUFT + k, c.setHSL(0.24 + rnd() * 0.05, 0.4, 0.13 + rnd() * 0.14)); });

  // finish gantry: chequered beam, two rows of lamps, the line on the road
  const chequer = paint(512, 32, (g) => { for (let x = 0; x < 32; x++) for (let y = 0; y < 2; y++) { g.fillStyle = (x + y) % 2 ? '#17181a' : '#f7f4ee'; g.fillRect(x * 16, y * 16, 16, 16); } }); const gate = at(34);
  for (const z of [-7.7, 7.7]) { put(new BoxGeometry(0.42, 6.1, 0.42).translate(0, 3.05, z), steel, gate); put(new BoxGeometry(1.2, 0.3, 1.2).translate(0, 0.15, z), concrete, gate); }
  put(new BoxGeometry(0.7, 1.15, 15.8).translate(0, 5.7, 0), red, gate); for (const s of [-1, 1]) put(new PlaneGeometry(15.8, 0.5).rotateY((s * Math.PI) / 2).translate(s * 0.36, 5.38, 0), new MeshStandardMaterial({ map: chequer, roughness: 0.5 }), gate, false);
  const band = paint(256, 16, (g) => { for (let x = 0; x < 16; x++) for (let y = 0; y < 1; y++) { g.fillStyle = x % 2 ? '#fff' : '#1a1a1c'; g.fillRect(x * 16, 0, 16, 8); g.fillStyle = x % 2 ? '#1a1a1c' : '#fff'; g.fillRect(x * 16, 8, 16, 8); } }); put(flat(12.2, 1.5).rotateY(Math.PI / 2).translate(0, 0.014, 0), new MeshStandardMaterial({ map: band, roughness: 0.7 }), gate, false);
  const LAMPS = 26; const bulbs = new InstancedMesh(new SphereGeometry(0.13, 12, 10), new MeshBasicMaterial({ color: '#ffffff' }), LAMPS); for (let i = 0; i < LAMPS; i++) { o.position.set(-0.42, 6.05, (i / (LAMPS - 1) - 0.5) * 14.4); o.rotation.set(0, 0, 0); o.scale.setScalar(1); o.updateMatrix(); bulbs.setMatrixAt(i, o.matrix); } gate.add(bulbs);

  // flags along the grass
  const flags = Array.from({ length: 9 }, (_, i) => { const g = at((i / 9 - 0.5) * LOOP + 5); put(new CylinderGeometry(0.05, 0.07, 6.4, 8).translate(0, 3.2, -12.6), steel, g); const cloth = new Mesh(new PlaneGeometry(1.9, 1.1, 10, 1).translate(0.95, 0, 0), i % 3 ? red : cream); cloth.position.set(0, 5.75, -12.6); cloth.castShadow = true; g.add(cloth); return cloth; });

  /* the field */
  const puff = paint(64, 64, (g) => { const r = g.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, 'rgba(255,255,255,.8)'); r.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = r; g.fillRect(0, 0, 64, 64); });
  const number = (n, ink) => paint(256, 256, (g) => { g.beginPath(); g.arc(128, 128, 122, 0, 7); g.fillStyle = '#fbf8f1'; g.fill(); g.fillStyle = ink; g.font = `800 ${n > 99 ? 118 : 168}px "Saira Variable", sans-serif`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(String(n), 128, 140); });
  // stage name: above the far cars, on the road in front of the near ones, so no pill hides a door number
  const pill = (text) => paint(512, 84, (g) => { g.font = '650 48px "Saira Variable", sans-serif'; const w = g.measureText(text).width + 48; g.fillStyle = 'rgba(28,26,25,.86)'; g.beginPath(); g.roundRect(256 - w / 2, 2, w, 80, 12); g.fill(); g.fillStyle = '#fff'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, 256, 46); });
  const field = PLACE.map(([x, z], i) => { const g = new Group(); g.userData.i = i; track.add(g); const smoke = Array.from({ length: 5 }, () => { const s = new Sprite(new SpriteMaterial({ map: puff, color: '#f1e8dc', transparent: true, opacity: 0, depthWrite: false })); g.add(s); return s; }); const reach = new Mesh(new BoxGeometry(4.8, 1.5, 2.2).translate(0, 0.75, 0), new MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false })); g.add(reach); return { g, x, z, smoke, up: 0, shown: '', body: null, off: rnd() * 9, live: 0 }; });
  let run = 0; const narrow = () => camera.aspect < 1.4;

  return {
    eye: [7.6, 6.1, 25], look: [1.5, 3.1, -1], fov: 29, get aspect() { return narrow() ? 1.3 : 2.0; }, sway: 1.5, hot: field.map((f) => f.g),
    setData(d) {
      const cars = d?.cars || []; field.forEach((f, i) => {
        const one = cars[i]; f.g.visible = Boolean(one) || !cars.length; const id = one ? `${one.type}${one.color}${one.count}` : ''; if (id === f.shown) return; f.shown = id; if (f.body) f.g.remove(f.body); f.body = null; if (!one) return;
        f.live = one.count > 0 ? 1 : 0; const body = car(one.type, one.color, 0.7); f.body = new Group(); f.body.add(body); f.g.add(f.body); if (one.count == null) return;
        const plate = new MeshStandardMaterial({ map: number(one.count, '#1c1a19'), transparent: true, roughness: 0.5, polygonOffset: true, polygonOffsetFactor: -4 }); const W = { sedan: 1.84, suv: 1.92, hatch: 1.76, pickup: 1.9 }[one.type] || 1.84;
        const side = new Mesh(new PlaneGeometry(0.92, 0.92), plate); side.position.set(0.05, 0.72, W / 2 + 0.035); side.rotation.x = -0.05; f.body.add(side); const lid = new Mesh(new PlaneGeometry(0.86, 0.86).rotateX(-Math.PI / 2), plate); lid.position.set(1.42, one.type === 'suv' || one.type === 'pickup' ? 1.16 : 1.0, 0); lid.rotation.z = -0.13; f.body.add(lid);
        if (one.label) { const tag = new Sprite(new SpriteMaterial({ map: pill(one.label), transparent: true, depthTest: false })); const k = (narrow() ? 1.6 : 1) * (f.z < 0 ? 1.2 : 1); tag.scale.set(3.9 * k, 0.64 * k, 1); tag.renderOrder = 5; tag.position.set(0, f.z < 0 ? 2.15 : 0.1, f.z < 0 ? 0 : 2.5); f.body.add(tag); }
      });
    },
    update(t, dt, { open, live, mouse, ground }) {
      const e = (r) => 1 - Math.pow(1 - r, dt); const v = (0.2 + (live ? clamp(mouse.x, -1, 1) * 0.05 : 0)) * dt; run += v;
      for (const m of [tar, road.material.normalMap]) m.offset.x = (run / LOOP) * 11 % 1; kerbMap.offset.x = (run / 8) % 1; turf.offset.x = (run / LOOP) * 11 % 1; gravel.offset.x = (run / LOOP) * 30 % 1; net.offset.x = (run / LOOP) * LOOP * 2.4 % 1;
      slide.forEach(([g, x]) => { g.position.x = wrap(x - run); g.visible = Math.abs(g.position.x) < 46; });
      const lay = (mesh, list, set) => { list.forEach(set); mesh.instanceMatrix.needsUpdate = true; }; o.rotation.set(0, 0, 0); o.scale.setScalar(1);
      lay(tyres, tyreAt, (x, i) => { for (let r = 0; r < 3; r++) { o.position.set(wrap(x - run), 0.12 + r * 0.24, -10.75 + (i % 2) * 0.12); o.updateMatrix(); tyres.setMatrixAt(i * 3 + r, o.matrix); } }); if (tyres.instanceColor && !tyres.userData.ok) { tyres.userData.ok = 1; tyres.instanceColor.needsUpdate = true; }
      for (let i = 0; i < POSTS; i++) { o.position.set(wrap(i * (LOOP / POSTS) - run), 0, -11.1); o.updateMatrix(); posts.setMatrixAt(i, o.matrix); } posts.instanceMatrix.needsUpdate = true;
      for (let i = 0; i < RAIL; i++) { o.position.set(wrap(i * (LOOP / RAIL) - run), 0, 9.36); o.updateMatrix(); railPosts.setMatrixAt(i, o.matrix); } railPosts.instanceMatrix.needsUpdate = true;
      treeAt.forEach((tr, i) => { const x = wrap(tr.x - run); o.position.set(x, 0, tr.z); o.scale.setScalar(tr.s * 0.8); o.updateMatrix(); stems.setMatrixAt(i, o.matrix); const b = Math.sin(t * 0.9 + tr.sway) * 0.09; for (let k = 0; k < TUFT; k++) { const [px, py, pz, ps] = tr.tuft[k]; o.position.set(x + px * tr.s + b * py * 0.4, py * tr.s, tr.z + pz * tr.s); o.scale.setScalar(tr.s * ps); o.updateMatrix(); leaves.setMatrixAt(i * TUFT + k, o.matrix); } }); leaves.instanceMatrix.needsUpdate = stems.instanceMatrix.needsUpdate = true;
      o.scale.setScalar(1); crowd.forEach(({ bodies, heads, seat, g }) => { if (!g.visible) return; const lead = -g.position.x; seat.forEach(([x, y, z, p], i) => { const near = Math.exp(-(((x - lead) / 5) ** 2)); o.position.set(x, y + Math.abs(Math.sin(t * 5 + p)) * (0.03 + near * 0.2), z); o.updateMatrix(); bodies.setMatrixAt(i, o.matrix); heads.setMatrixAt(i, o.matrix); }); bodies.instanceMatrix.needsUpdate = heads.instanceMatrix.needsUpdate = true; });
      flags.forEach((f, i) => { const p = f.geometry.attributes.position; for (let k = 0; k < p.count; k++) p.setZ(k, Math.sin(p.getX(k) * 2.6 - t * 5 + i) * 0.17 * p.getX(k)); p.needsUpdate = true; });
      const crossing = clamp(1 - Math.abs(gate.position.x) / 16, 0, 1); for (let i = 0; i < LAMPS; i++) { const on = (Math.sin(t * 9 - i * 0.7) > 0 ? 1 : 0.35) * (0.35 + crossing * 2.6); bulbs.setColorAt(i, c.setRGB(1.3 * on, 0.95 * on, 0.5 * on)); } bulbs.instanceColor.needsUpdate = true;
      field.forEach((f, i) => {
        f.up += ((open === i ? 1 : 0) - f.up) * e(0.07); const near = live && open < 0 ? Math.exp(-((ground.x - f.g.position.x) ** 2 + (ground.z - f.g.position.z) ** 2) / 14) : 0;
        const x = f.x + Math.sin(t * 0.33 + f.off) * 0.75 + f.up * 1.6 + near * 0.7 + (1 - f.live) * -0.5; const z = f.z + Math.sin(t * 0.27 + f.off * 2) * 0.35; const old = f.g.position.z; f.g.position.set(x, 0, z); f.g.rotation.y = clamp((old - z) * 6 / Math.max(dt, 0.2), -0.07, 0.07);
        if (f.body) { f.body.position.y = Math.sin(t * 17 + f.off) * 0.006; f.body.rotation.z = 0.004 * Math.sin(t * 7 + f.off) + f.up * 0.016; f.body.children[0].userData.wheels?.forEach((w) => { w.rotation.z -= v / 0.34 * (1 + f.up * 0.4); }); }
        f.smoke.forEach((s, k) => { const life = (t * 1.6 + k / 5 + f.off) % 1; s.position.set(-2.3 - life * 2.6, 0.2 + life * 0.5, k % 2 ? 0.7 : -0.7); s.scale.setScalar(0.4 + life * 1.5); s.material.opacity = (0.05 + f.up * 0.4 + near * 0.16) * (1 - life) * f.live; });
      });
      if ((t * 20 | 0) % 2) redraw();
    },
  };
}
