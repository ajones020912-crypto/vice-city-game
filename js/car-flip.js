/*
 * CAR_FLIP_V1: a hard enough hit throws a road car into the air and rolls it. It lands on its wheels, side or roof.
 * The state lives in c.flip (roll angle, spin, height of the body's centre above the ground); stepCar hands the car to
 * step() while it is set, and place() draws it. Pure physics, no scene objects.
 * window.VCFlip = { hit, step, place, right }
 */
(function () {
  'use strict';
  const HEIGHT = { van: 2.15, swat: 2.15, suv: 1.75, sports: 1.2, rareCoupe: 1.2 };   // otherwise 1.45
  const TIPPY = { suv: 1.15, van: 1.05, swat: .75, sports: .85, rareCoupe: .85 };     // how readily each rolls
  const NEED = 19, G = 12.7, QUARTER = Math.PI / 2;
  const clamp = (v, a, b) => v < a ? a : v > b ? b : v;
  const half = c => [c.t.W / 2, (HEIGHT[c.tk] || 1.45) / 2];
  // height of the centre when the car touches the ground at roll angle q
  const support = (a, b, q) => Math.abs(Math.sin(q)) * a + Math.abs(Math.cos(q)) * b;
  const wrap = q => Math.atan2(Math.sin(q), Math.cos(q));
  const eligible = c => !!c && !c.t.boat && !c.t.aircraft && !c.t.bike && !!c.v.wheels && c.v.wheels.length === 4;

  // imp: closing speed (m/s); (nx, nz): the direction the hit pushes this car; other: mass of what hit it (0 = a wall).
  // Returns true when this hit starts a flip or throws a flipping car again.
  function hit(c, imp, nx, nz, other) {
    if (!eligible(c) || !(imp > 0) || (c.flip && c.flip.cool > 0)) return false;
    const lat = nx * Math.cos(c.h) - nz * Math.sin(c.h);   // sideways part of the hit: T-bones roll far easier
    const mass = other ? clamp(other / c.t.mass, .5, 1.8) : 1;
    const score = imp * (.7 + .5 * Math.min(1, Math.abs(lat))) * Math.sqrt(mass) * (TIPPY[c.tk] || 1);
    if (!(score >= NEED)) return false;
    const s = clamp((score - NEED) / 18, 0, 1), side = Math.abs(lat) > .25 ? Math.sign(lat) : Math.random() < .5 ? 1 : -1;
    const [, b] = half(c), f = c.flip || (c.flip = { q: 0, y: b });
    f.w = -side * (4.6 + 6 * s); f.vy = 3.2 + 3 * s; f.t = 0; f.cool = .35; f.rest = false; f.righting = false; f.push = 0;
    return true;
  }

  // Start rocking a car that came to rest on its side or roof back onto its wheels.
  function right(c) { const f = c.flip; if (f && f.rest) { f.righting = true; f.rest = false; } }

  // Advances the roll. Returns { land: hardness of a landing this step or 0, scrape: body sliding on the ground,
  // done: 'upright' | 'stopped' | null }. 'upright' clears c.flip.
  function step(c, dt) {
    const f = c.flip, out = { land: 0, scrape: false, done: null };
    if (!f) return out;
    const [a, b] = half(c);
    f.cool -= dt;
    if (f.righting) {
      const q = wrap(f.q), turn = 2.6 * dt;
      f.q = Math.abs(q) <= turn ? 0 : q - Math.sign(q) * turn; f.y = support(a, b, f.q);
      if (!f.q) { c.flip = null; out.done = 'upright'; }
      return out;
    }
    if (f.rest) return out;
    f.t += dt; f.vy -= G * dt; f.y += f.vy * dt; f.q += f.w * dt;
    const need = support(a, b, f.q);
    if (f.y <= need) {
      if (f.vy < -3) { out.land = -f.vy - 3; f.w *= .72; }
      f.vy = f.vy < -2.5 ? -f.vy * .28 : 0; f.y = need;
    }
    if (f.y <= need + .03) {
      // gravity tips the body over whichever edge it is balanced on, toward its nearest face
      const sn = Math.sin(f.q), cs = Math.cos(f.q), slope = Math.sign(sn) * cs * a - Math.sign(cs) * sn * b;
      f.w += -9.8 * slope / (.6 * (a * a + b * b)) * dt; f.w *= Math.exp(-1.6 * dt);
      out.scrape = Math.abs(wrap(f.q)) > .9;
      const flat = Math.round(f.q / QUARTER) * QUARTER;
      if (f.t > 5 || (Math.abs(f.w) < 1.2 && Math.abs(f.q - flat) < .12 && f.vy === 0)) {
        f.q = wrap(flat); f.w = 0; f.vy = 0; f.y = support(a, b, f.q);
        if (Math.abs(f.q) < .1) { c.flip = null; out.done = 'upright'; }
        else { f.rest = true; out.done = 'stopped'; }
      }
    }
    return out;
  }

  // Draws the roll about the middle of the body; call after the car has been placed normally.
  function place(c) {
    const ch = c.v.ch, f = c.flip;
    if (!f) { if (c._flipped) { c._flipped = false; ch.position.x = 0; } return; }
    const [, b] = half(c);
    ch.rotation.set(0, 0, f.q); ch.position.set(b * Math.sin(f.q), f.y - b * Math.cos(f.q), 0); c._flipped = true;
  }

  const api = { hit, step, place, right };
  if (typeof window !== 'undefined') window.VCFlip = api;
  if (typeof module !== 'undefined') module.exports = api;
})();
