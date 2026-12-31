/*
 * SUSPENSION_V1: the body of every road car rides on springs above its wheels. It squats when you accelerate, dives
 * under braking, leans out of corners and bobs after kerbs and crashes, while each wheel stays on the ground under it.
 * Looks only: driving physics is untouched. Only cars near the player are simulated.
 * window.VCSuspension.update(cars, dt, px, pz, groundFor) runs right after the cars are placed.
 */
(function () {
  'use strict';
  // w: spring speed (rad/s, higher is firmer), z: damping (lower bounces more), roll / pitch: how far the body tips
  const SEDAN = { w: 10, z: .36, roll: 1, pitch: 1 };
  const TUNE = {
    sports: { w: 14, z: .55, roll: .55, pitch: .6 }, rareCoupe: { w: 14, z: .55, roll: .55, pitch: .6 },
    police: { w: 11.5, z: .45, roll: .8, pitch: .85 }, airportPolice: { w: 11.5, z: .45, roll: .8, pitch: .85 },
    suv: { w: 8.5, z: .32, roll: 1.3, pitch: 1.2 }, van: { w: 8, z: .34, roll: 1.4, pitch: 1.25 }, swat: { w: 9, z: .45, roll: 1.1, pitch: 1 },
  };
  const RANGE = 90, clamp = (v, a, b) => v < a ? a : v > b ? b : v;

  function rest(c) {
    for (const w of c.v.wheels) if (w.piv) w.piv.position.y = c.t.wr;
    c.sus = null;
  }

  function step(c, dt, ground) {
    const t = c.t, k = TUNE[c.tk] || SEDAN, sn = Math.sin(c.h), cs = Math.cos(c.h), vf = c.vx * sn + c.vz * cs;
    const s = c.sus || (c.sus = { h: 0, vh: 0, p: 0, vp: 0, r: 0, vr: 0, y: c.y, vy: 0, vf, acc: 0 });
    // ground under each wheel, and the slope it makes
    let f = 0, b = 0, l = 0, r = 0;
    const g = c.v.wheels.map(w => {
      const x = w.piv.position.x, z = w.piv.position.z, y = ground(c.x + sn * z + cs * x, c.z + cs * z - sn * x);
      if (z > 0) f += y / 2; else b += y / 2;
      if (x > 0) l += y / 2; else r += y / 2;
      return y;
    });
    // weight transfer from how the car's speed and direction are changing
    s.acc += (clamp((vf - s.vf) / dt, -28, 28) - s.acc) * Math.min(1, dt * 12); s.vf = vf;
    const tp = clamp(-Math.atan2(f - b, t.wb), -.3, .3) - clamp(s.acc * .0028 * k.pitch, -.055, .065);
    const tr = clamp(Math.atan2(l - r, t.W - .4), -.25, .25) + clamp(vf * (c.yr || 0) * .0042 * k.roll, -.085, .085);
    // the body lags behind sudden vertical changes of the car (kerbs, ramps, landings)
    const vy = clamp((c.y - s.y) / dt, -5, 5);
    s.vh -= clamp(vy - s.vy, -2.5, 2.5) * .8; s.y = c.y; s.vy = vy;
    const k2 = k.w * k.w, d = 2 * k.z * k.w;
    s.vh += (-k2 * s.h - d * s.vh) * dt; s.h += s.vh * dt;
    if (s.h < -.08 || s.h > .1) { s.h = clamp(s.h, -.08, .1); s.vh = 0; }
    s.vp += ((tp - s.p) * k2 - d * s.vp) * dt; s.p = clamp(s.p + s.vp * dt, -.34, .34);
    s.vr += ((tr - s.r) * k2 - d * s.vr) * dt; s.r = clamp(s.r + s.vr * dt, -.3, .3);

    const ch = c.v.ch, sp = Math.sin(s.p), cp = Math.cos(s.p), sr = Math.sin(s.r), cr = Math.cos(s.r);
    ch.rotation.set(s.p, 0, s.r); ch.position.y = s.h;
    // wheels ignore the body: put each axle one radius above its own patch of ground, within the spring travel
    c.v.wheels.forEach((w, i) => {
      const p = w.piv.position, want = ((g[i] - c.y + t.wr - s.h + p.z * sp) / cp - p.x * sr) / cr;
      p.y = clamp(want, t.wr - .11, t.wr + .11);
    });
  }

  function update(cars, dt, px, pz, groundFor) {
    if (!(dt > 0)) return;
    const h = Math.min(dt, .05);
    for (const c of cars) {
      const t = c.t, v = c.v;
      if (t.aircraft || t.boat || t.bike || !v.wheels || v.wheels.length !== 4) continue;
      const near = !c.dead && !c.flip && Math.abs(c.x - px) < RANGE && Math.abs(c.z - pz) < RANGE;
      if (near) step(c, h, groundFor(c)); else if (c.sus) rest(c);
    }
  }

  window.VCSuspension = { update };
})();
