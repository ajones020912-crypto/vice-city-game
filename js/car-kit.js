/*
 * Vice City 3D — car kit (CAR_KIT_V1)
 * Road cars assembled ("kitbashed") from one shared set of parts: lofted bodies with real wheel arches, a glasshouse
 * with pillars and a painted roof, grilles, lamp units, mirrors, door seams and handles, wipers, plates, exhausts,
 * and multi-spoke wheels with tyres, brake discs and calipers. Original designs, no real makes.
 * window.VCCarKit.geos(THREE, carType, key) -> { body, gh, glass, trim, head, tail, rev } for every road car
 * window.VCCarKit.wheelGeo(THREE, radius, key), window.VCCarKit.wheelMat(THREE) -> wheels for any road car
 * Car space: y up from the ground, +z forward. Parts are merged, so a car keeps the same number of draw calls.
 */
(function () {
  'use strict';
  const geoCache = new Map(), wheelCache = new Map();
  let wheelMaterial = null, glassMaterial = null;

  const BODY = { sports: 'sports', rareCoupe: 'sports', suv: 'suv', sedan: 'sedan', taxi: 'sedan', police: 'sedan', airportPolice: 'sedan', van: 'van', swat: 'van' };
  // side view, front to back: top = [z, deck height, half width as a share of W/2], cabin = the four glass corners
  const SHAPES = {
    sedan: {
      sill: 0.29, fender: 0.02,
      top: [[2.38, 0.64, 0.7], [2.34, 0.73, 0.82], [2.24, 0.79, 0.9], [2.0, 0.84, 0.96], [1.4, 0.9, 0.99], [0.85, 0.95, 1], [-0.5, 0.98, 1], [-1.45, 0.99, 0.99], [-2.0, 0.98, 0.96], [-2.24, 0.95, 0.91], [-2.34, 0.89, 0.85], [-2.38, 0.76, 0.76]],
      cab: { z0: 0.95, z1: 0.16, z2: -0.8, z3: -1.66, y1: 1.43, y2: 1.43, top: 0.6 },
      pillars: [-0.28], doors: [0.82, -0.26, -1.12], handles: [-0.05, -0.93], lamp: 0.66, tailY: 0.77, grille: 0.15,
    },
    sports: {
      sill: 0.21, fender: 0.085,
      top: [[2.2, 0.46, 0.66], [2.16, 0.53, 0.8], [2.02, 0.59, 0.9], [1.7, 0.7, 0.97], [1.3, 0.77, 1], [0.7, 0.8, 0.98], [-0.1, 0.83, 0.95], [-1.0, 0.89, 1], [-1.6, 0.92, 1], [-2.04, 0.91, 0.96], [-2.16, 0.86, 0.9], [-2.2, 0.72, 0.82]],
      cab: { z0: 0.85, z1: 0.0, z2: -0.55, z3: -1.55, y1: 1.18, y2: 1.17, top: 0.55 },
      pillars: [-0.62], doors: [0.72, -0.62], handles: [-0.4], lamp: 0.46, tailY: 0.72, grille: 0.05,
    },
    suv: {
      sill: 0.38, fender: 0.03,
      top: [[2.4, 0.82, 0.76], [2.36, 0.94, 0.86], [2.22, 1.02, 0.93], [1.9, 1.08, 0.97], [1.05, 1.14, 0.99], [-2.2, 1.16, 0.99], [-2.34, 1.12, 0.95], [-2.4, 0.98, 0.89]],
      cab: { z0: 1.12, z1: 0.48, z2: -2.08, z3: -2.34, y1: 1.76, y2: 1.74, top: 0.76 },
      pillars: [-0.22, -1.34], doors: [0.98, -0.2, -1.3], handles: [0.02, -1.08], lamp: 0.85, tailY: 0.98, grille: 0.22,
    },
    van: {
      sill: 0.34, fender: 0.02,
      top: [[2.52, 0.78, 0.76], [2.47, 0.92, 0.86], [2.34, 1.04, 0.93], [2.12, 1.15, 0.97], [1.7, 1.27, 0.99], [0.8, 1.31, 1], [-2.36, 1.32, 0.99], [-2.46, 1.28, 0.96], [-2.5, 1.14, 0.92]],
      cab: { z0: 1.74, z1: 0.98, z2: -2.32, z3: -2.45, y1: 2.12, y2: 2.16, top: 0.85 },
      pillars: [0.45], doors: [1.6, 0.45, -0.95], handles: [0.65, -0.75], lamp: 0.9, tailY: 1.02, grille: 0.22, panelFrom: 0.45,
    },
  };

  // ---- geometry helpers
  // Smooth shading that keeps hard edges: a vertex averages only the neighbouring faces within ~40 degrees of its own.
  function creaseNormals(T, pos) {
    const n = pos.length / 3, face = [], at = new Map(), nor = new Float32Array(pos.length);
    const a = new T.Vector3(), b = new T.Vector3(), c = new T.Vector3(), key = i => Math.round(pos[i * 3] * 500) + ',' + Math.round(pos[i * 3 + 1] * 500) + ',' + Math.round(pos[i * 3 + 2] * 500);
    for (let f = 0; f < n / 3; f++) {
      a.fromArray(pos, f * 9); b.fromArray(pos, f * 9 + 3); c.fromArray(pos, f * 9 + 6);
      face.push(new T.Vector3().subVectors(c, b).cross(a.clone().sub(b)));
      for (let k = 0; k < 3; k++) { const id = key(f * 3 + k); if (!at.has(id)) at.set(id, []); at.get(id).push(f); }
    }
    const unit = face.map(v => v.clone().normalize()), sum = new T.Vector3();
    for (let i = 0; i < n; i++) {
      const own = unit[(i / 3) | 0]; sum.set(0, 0, 0);
      for (const f of at.get(key(i))) if (unit[f].dot(own) > 0.76) sum.add(face[f]);
      sum.normalize().toArray(nor, i * 3);
    }
    return nor;
  }

  // A list of parts merged into one geometry, with a vertex colour per part.
  function Kit(T) {
    const pos = [], nor = [], col = [], uv = [];
    const push = (g, c) => {
      const s = g.index ? g.toNonIndexed() : g;
      const p = s.attributes.position, n = s.attributes.normal;
      for (let i = 0; i < p.count; i++) {
        pos.push(p.getX(i), p.getY(i), p.getZ(i)); nor.push(n.getX(i), n.getY(i), n.getZ(i)); col.push(c[0], c[1], c[2]);
        uv.push(p.getX(i) * 0.45 + 0.5, p.getZ(i) * 0.2 + 0.5);
      }
    };
    const kit = {
      add(g, c, x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0) {
        g.applyMatrix4(new T.Matrix4().compose(new T.Vector3(x, y, z), new T.Quaternion().setFromEuler(new T.Euler(rx, ry, rz)), new T.Vector3(1, 1, 1)));
        push(g, c); return kit;
      },
      box(w, h, d, c, x, y, z, rx, ry, rz) { return kit.add(new T.BoxGeometry(w, h, d), c, x, y, z, rx, ry, rz); },
      // a disc / tube facing along z (lamps, exhausts) or x (hubs)
      tube(r, len, c, x, y, z, seg = 12, axis = 'z') {
        const g = new T.CylinderGeometry(r, r, len, seg); if (axis === 'z') g.rotateX(Math.PI / 2); else g.rotateZ(Math.PI / 2);
        return kit.add(g, c, x, y, z);
      },
      // a square bar from point a to point b (pillars, window frames)
      bar(a, b, w, h, c) {
        const A = new T.Vector3(...a), B = new T.Vector3(...b), d = B.clone().sub(A), g = new T.BoxGeometry(w, h, d.length());
        g.applyMatrix4(new T.Matrix4().compose(A.add(B).multiplyScalar(0.5), new T.Quaternion().setFromUnitVectors(new T.Vector3(0, 0, 1), d.normalize()), new T.Vector3(1, 1, 1)));
        push(g, c); return kit;
      },
      // skin lofted over cross-sections: rings ordered by increasing z, points anticlockwise seen from the front
      loft(rings, closed, caps, c) {
        const p = [];
        const tri = (a, b, d) => p.push(...a, ...b, ...d);
        const P = (r, j) => [r.pts[j][0], r.pts[j][1], r.z];
        for (let i = 0; i < rings.length - 1; i++) {
          const A = rings[i], B = rings[i + 1], n = A.pts.length;
          for (let j = 0; j < (closed ? n : n - 1); j++) { const k = (j + 1) % n; tri(P(A, j), P(A, k), P(B, k)); tri(P(A, j), P(B, k), P(B, j)); }
        }
        if (caps) for (const [r, front] of [[rings[0], false], [rings[rings.length - 1], true]]) {
          const n = r.pts.length, mid = [0, r.pts.reduce((s, q) => s + q[1], 0) / n, r.z];
          for (let j = 0; j < n; j++) front ? tri(mid, P(r, j), P(r, (j + 1) % n)) : tri(mid, P(r, (j + 1) % n), P(r, j));
        }
        const nr = creaseNormals(T, p);
        for (let i = 0; i < p.length; i += 3) { pos.push(p[i], p[i + 1], p[i + 2]); nor.push(nr[i], nr[i + 1], nr[i + 2]); col.push(c[0], c[1], c[2]); uv.push(p[i] * 0.45 + 0.5, p[i + 2] * 0.2 + 0.5); }
        return kit;
      },
      geometry() {
        const g = new T.BufferGeometry();
        g.setAttribute('position', new T.Float32BufferAttribute(pos, 3));
        g.setAttribute('normal', new T.Float32BufferAttribute(nor, 3));
        g.setAttribute('color', new T.Float32BufferAttribute(col, 3));
        g.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
        g.computeBoundingSphere();
        return g;
      },
    };
    return kit;
  }

  const mirrorRing = half => half.concat(half.slice(1, -1).reverse().map(([x, y]) => [-x, y]));
  function sample(keys, z) { // keys run front (+z) to back; a smooth monotone curve through them
    const k = keys.slice().reverse(), n = k.length;
    if (z <= k[0][0]) return k[0];
    if (z >= k[n - 1][0]) return k[n - 1];
    let i = 0; while (z > k[i + 1][0]) i++;
    const a = k[i], b = k[i + 1], h = b[0] - a[0], t = (z - a[0]) / h, t2 = t * t, t3 = t2 * t;
    const value = c => {
      const slope = j => (k[j + 1][c] - k[j][c]) / (k[j + 1][0] - k[j][0]);
      const tangent = j => {
        if (j === 0) return slope(0);
        if (j === n - 1) return slope(n - 2);
        const p = slope(j - 1), q = slope(j);
        return p * q <= 0 ? 0 : 2 * p * q / (p + q);
      };
      return (2 * t3 - 3 * t2 + 1) * a[c] + (t3 - 2 * t2 + t) * h * tangent(i) + (3 * t2 - 2 * t3) * b[c] + (t3 - t2) * h * tangent(i + 1);
    };
    return [z, value(1), value(2)];
  }

  const C = {
    paint: [1, 1, 1], black: [0.012, 0.012, 0.014], dark: [0.04, 0.042, 0.048], seam: [0.006, 0.006, 0.008],
    chrome: [0.72, 0.74, 0.78], steel: [0.36, 0.38, 0.41], plate: [0.82, 0.82, 0.76], amber: [0.9, 0.4, 0.03],
    seat: [0.075, 0.06, 0.05], rubber: [0.016, 0.016, 0.018], tread: [0.006, 0.006, 0.007], wall: [0.03, 0.03, 0.033], red: [0.45, 0.02, 0.02],
  };

  // tinted, see-through and mirror-like enough to pick up the sky
  function glass(T) {
    return glassMaterial || (glassMaterial = new T.MeshPhysicalMaterial({ color: 0x101c24, roughness: 0.03, metalness: 0.8, envMapIntensity: 2.4, clearcoat: 1, clearcoatRoughness: 0.02, transparent: true, opacity: 0.66, depthWrite: false }));
  }

  function geos(T, t, key) {
    const kind = BODY[key];
    if (!kind) return null;
    const id = key + ':' + t.L + ':' + t.W;
    if (geoCache.has(id)) return geoCache.get(id);
    const S = SHAPES[kind], H = t.W / 2, L2 = t.L / 2, cab = S.cab;
    const frontZ = S.top[0][0], rearZ = S.top[S.top.length - 1][0];
    const R = t.wr * 1.22 + 0.025, axles = [t.wb / 2, -t.wb / 2];
    const at = z => { const s = sample(S.top, z); return { deck: s[1], hw: H * s[2] }; };
    const floor = z => { // sill line, lifted over each wheel
      let y = S.sill;
      for (const a of axles) { const d = Math.abs(z - a); if (d < R) y = Math.max(y, t.wr + Math.sqrt(R * R - d * d)); }
      return y;
    };

    const body = Kit(T), trim = Kit(T), head = Kit(T), tail = Kit(T);

    // ---- painted lower body: rounded sides, a shoulder crease and fenders that swell over the wheels
    const zs = new Set(S.top.map(k => k[0]));
    for (let z = rearZ; z < frontZ; z += 0.12) zs.add(+z.toFixed(3));
    for (const a of axles) for (let i = 0; i <= 20; i++) zs.add(+(a - R * Math.cos(Math.PI * i / 20)).toFixed(3));
    const rings = [...zs].filter(z => z >= rearZ && z <= frontZ).sort((a, b) => a - b).map(z => {
      const { deck, hw } = at(z), yb = Math.min(floor(z), deck - 0.1);
      const lift = axles.reduce((sum, a) => sum + S.fender * Math.exp(-(((z - a) / 0.42) ** 2)), 0);
      const shoulder = Math.max(yb + 0.075, deck - 0.13 + lift), mid = Math.max(yb + 0.06, Math.min((S.sill + deck) / 2 + 0.02, shoulder - 0.015));
      return {
        z, pts: mirrorRing([[0, yb], [hw - 0.11, yb], [hw - 0.04, yb + 0.012], [hw - 0.012, yb + 0.04], [hw, mid], [hw - 0.008, shoulder],
          [hw - 0.03, deck - 0.055 + lift], [hw - 0.065, deck - 0.018 + lift], [hw - 0.14, deck + 0.004 + lift], [hw * 0.55, deck + 0.018], [hw * 0.28, deck + 0.03], [0, deck + 0.035]]),
      };
    });
    body.loft(rings, true, true, C.paint);

    // ---- glasshouse: curved see-through shell, painted roof skin and pillars
    const beltW = z => at(z).hw - 0.11, topW = H * cab.top, deck = z => at(z).deck - 0.01;
    const roofY = z => { const t = (z - cab.z2) / (cab.z1 - cab.z2); return cab.y2 + (cab.y1 - cab.y2) * t + 0.035 * Math.sin(Math.PI * Math.max(0, Math.min(1, t))); };
    const d3 = deck(cab.z3), d0 = deck(cab.z0), stations = [];
    const glassRun = (from, to, fy, ty, fw, tw, bow, n) => { // windscreen / rear window, bowed outwards
      for (let i = 0; i < n; i++) { const t = i / n, z = from + (to - from) * t; stations.push({ z, yt: fy + (ty - fy) * t + bow * Math.sin(Math.PI * t), wt: fw + (tw - fw) * t }); }
    };
    glassRun(cab.z3, cab.z2, d3 + 0.04, cab.y2, beltW(cab.z3) - 0.06, topW, 0.04, 5);
    for (let i = 0; i < 6; i++) { const z = cab.z2 + (cab.z1 - cab.z2) * i / 6; stations.push({ z, yt: roofY(z), wt: topW }); }
    glassRun(cab.z1, cab.z0, cab.y1, d0 + 0.04, topW, beltW(cab.z0) - 0.06, 0.035, 5);
    stations.push({ z: cab.z0, yt: d0 + 0.04, wt: beltW(cab.z0) - 0.06 });
    const corner = q => [q.wt, q.yt - Math.min(0.05, (q.yt - deck(q.z)) * 0.4)];
    const cring = q => {
      const wb = beltW(q.z), yb = deck(q.z), [wt, yc] = corner(q), inner = wt - 0.1;
      const half = [[wb, yb], [wb + (wt - wb) * 0.42 + 0.018, yb + (yc - yb) * 0.45], [wt + 0.012, yb + (yc - yb) * 0.86], [wt - 0.025, yc + (q.yt - yc) * 0.75], [inner, q.yt + 0.006], [inner * 0.5, q.yt + 0.022], [0, q.yt + 0.028]];
      return { z: q.z, pts: half.concat(half.slice(0, -1).reverse().map(([x, y]) => [-x, y])) };
    };
    const gh = Kit(T).loft(stations.map(cring), false, false, C.paint).geometry();
    body.loft(stations.filter(q => q.z >= cab.z2 - 1e-6 && q.z <= cab.z1 + 1e-6).map(q => {
      const { pts } = cring(q), over = pts.slice(2, -2).map(([x, y]) => [x * 1.006, y + 0.008]);
      return { z: q.z, pts: over };
    }), false, false, C.paint);
    for (const s of [-1, 1]) {
      for (let i = 0; i < stations.length - 1; i++) { // A and C pillars follow the curve of the glass
        const a = stations[i], b = stations[i + 1], rear = b.z <= cab.z2 + 1e-6, front = a.z >= cab.z1 - 1e-6;
        const pt = q => [s * (corner(q)[0] + 0.004), corner(q)[1] + 0.004, q.z];
        if (rear) body.bar(pt(a), pt(b), S.panelFrom === undefined ? 0.1 : 0.07, 0.05, C.paint);
        else if (front) body.bar(pt(a), pt(b), 0.055, 0.045, C.paint);
        else trim.bar(pt(a), pt(b), 0.02, 0.02, C.black);
      }
      for (const z of S.pillars) trim.bar([s * (beltW(z) + 0.02), deck(z), z], [s * (topW + 0.014), roofY(z) - 0.05, z], 0.022, 0.08, C.black);
      // bright belt strip under the windows
      for (let i = 0; i < 8; i++) {
        const z0 = cab.z3 + 0.06 + (cab.z0 - cab.z3 - 0.12) * i / 8, z1 = cab.z3 + 0.06 + (cab.z0 - cab.z3 - 0.12) * (i + 1) / 8;
        trim.bar([s * (beltW(z0) + 0.012), deck(z0) + 0.015, z0], [s * (beltW(z1) + 0.012), deck(z1) + 0.015, z1], 0.014, 0.02, C.chrome);
      }
      // vans: solid painted cargo sides behind the cab
      if (S.panelFrom !== undefined) {
        const skin = q => { const p = cring(q).pts.slice(0, 4).map(([x, y]) => [s * (x + 0.012), y]); return { z: q.z, pts: s > 0 ? p : p.reverse() }; };
        const run = stations.filter(q => q.z >= cab.z2 - 1e-6 && q.z < S.panelFrom);
        run.push({ z: S.panelFrom, yt: roofY(S.panelFrom), wt: topW });
        body.loft(run.map(skin), false, false, C.paint);
      }
    }
    // ---- what you see through the glass: seats, headrests, dashboard and steering wheel
    const rows = kind === 'sports' ? [cab.z1 - 0.32] : kind === 'van' ? [cab.z1 - 0.5] : [cab.z1 - 0.3, Math.max(cab.z2 + 0.05, cab.z1 - 1.05)];
    const seatTop = Math.min(cab.y1, cab.y2) - 0.16;
    for (const z of rows) for (const x of [-0.37, 0.37]) {
      const base = at(z).deck + 0.02, h = Math.max(0.1, seatTop - 0.14 - base);
      trim.box(0.42, h, 0.12, C.seat, x, base + h / 2, z, -0.16).box(0.2, 0.13, 0.09, C.seat, x, base + h + 0.085, z - 0.05);
    }
    trim.box(beltW(cab.z0 - 0.3) * 1.8, 0.07, 0.3, C.dark, 0, at(cab.z0 - 0.3).deck + 0.06, cab.z0 - 0.3);
    trim.add(new T.TorusGeometry(0.15, 0.022, 6, 18), C.black, 0.37, at(cab.z0 - 0.45).deck + 0.12, cab.z0 - 0.48, -0.35);
    // wipers, lying on the lower windscreen
    const slope = (cab.y1 - d0) / (cab.z0 - cab.z1);
    for (const x of [-0.42, 0.14]) trim.bar([x, d0 + 0.09, cab.z0 - 0.03], [x + 0.34, d0 + 0.09 + 0.1 * slope, cab.z0 - 0.13], 0.018, 0.018, C.black);

    // ---- sides: door seams, handles, mirrors, sills, arch trim
    const side = z => at(z).hw - 0.004;
    for (const s of [-1, 1]) {
      // police doors are painted black between the arches
      if (key === 'police') for (const [a, b] of [[S.doors[0], S.doors[1]], [S.doors[1], S.doors[2]]])
        trim.box(0.012, 0.44, a - b - 0.04, C.black, s * (side((a + b) / 2) + 0.001), 0.64, (a + b) / 2);
      for (const z of S.doors) {
        const top = at(z).deck - 0.09, bottom = Math.max(floor(z) + 0.04, S.sill + 0.1);
        trim.box(0.008, top - bottom, 0.014, C.seam, s * (side(z) + 0.004), (top + bottom) / 2, z);
      }
      for (const z of S.handles) {
        const y = at(z).deck - 0.14;
        trim.box(0.022, 0.03, 0.16, C.chrome, s * (side(z) + 0.008), y, z).box(0.008, 0.055, 0.2, C.dark, s * (side(z) + 0.001), y, z);
      }
      // wing mirror: stalk, housing, glass
      const mz = cab.z0 - 0.14, my = deck(mz) + 0.12, mx = beltW(mz);
      trim.bar([s * mx, my - 0.07, mz], [s * (mx + 0.19), my - 0.01, mz - 0.02], 0.045, 0.03, C.black)
        .box(0.2, 0.13, 0.085, C.dark, s * (mx + 0.24), my + 0.03, mz - 0.02, 0, s * 0.1)
        .box(0.17, 0.1, 0.008, C.chrome, s * (mx + 0.236), my + 0.03, mz - 0.067, 0, s * 0.1);
      trim.box(0.05, 0.1, t.wb - 2 * R + 0.06, C.dark, s * (H - 0.045), S.sill + 0.03, 0);   // rocker
      for (const a of axles) {
        trim.add(new T.TorusGeometry(R, 0.02, 5, 16, Math.PI), C.dark, s * (side(a) - 0.004), t.wr, a, 0, Math.PI / 2, 0);
        const liner = new T.CylinderGeometry(R - 0.005, R - 0.005, 0.02, 16); liner.rotateZ(Math.PI / 2);
        trim.add(liner, C.black, s * (H - 0.34), t.wr, a);
      }
    }
    trim.box(t.W - 0.7, 0.1, t.L - 0.5, C.black, 0, S.sill - 0.01, 0);   // floor pan

    // ---- nose: grille, intake, splitter, headlamp units, plate
    const nose = frontZ + 0.002, ly = S.lamp, lx = at(frontZ).hw - 0.22, gw = lx * 2 - 0.48;
    const gh2 = S.grille, gy = ly - (S.grille > 0.2 ? 0.05 : 0.01);
    trim.box(gw + 0.05, gh2 + 0.04, 0.03, C.chrome, 0, gy, nose).box(gw, gh2, 0.03, C.black, 0, gy, nose + 0.012);
    for (let i = 1; i < 4 && gh2 > 0.08; i++) trim.box(gw - 0.02, 0.012, 0.016, C.steel, 0, gy - gh2 / 2 + i * gh2 / 4, nose + 0.028);
    trim.tube(Math.min(0.045, gh2 / 2), 0.02, C.chrome, 0, gy, nose + 0.036);
    const low = S.sill + 0.14;
    trim.box(gw + 0.16, 0.12, 0.04, C.black, 0, low, nose - 0.004).box(t.W * 0.78, 0.06, 0.16, C.dark, 0, S.sill + 0.03, frontZ - 0.05);
    trim.box(0.36, 0.11, 0.012, C.plate, 0, low + 0.01, nose + 0.024).box(0.22, 0.035, 0.014, C.dark, 0, low + 0.01, nose + 0.026);
    if (kind === 'sports') for (const s of [-1, 1]) { // slim swept headlamps set into the sloping nose
      const z = frontZ - 0.15, x = s * (at(z).hw - 0.24), y = at(z).deck + 0.012;
      trim.box(0.34, 0.03, 0.14, C.black, x, y, z, 0.3, s * 0.34);
      head.box(0.3, 0.02, 0.05, C.paint, x, y + 0.016, z + 0.03, 0.3, s * 0.34);
    } else for (const s of [-1, 1]) {
      trim.box(0.4, 0.17, 0.08, C.black, s * lx, ly, frontZ - 0.026, 0, s * 0.16);
      trim.box(0.42, 0.014, 0.05, C.chrome, s * lx, ly + 0.09, frontZ - 0.012, 0, s * 0.16);
      for (const d of [-0.085, 0.085]) head.tube(0.043, 0.03, C.paint, s * (lx + d), ly - 0.008, frontZ + 0.016 - s * s * d * 0.16);
      head.box(0.34, 0.02, 0.02, C.paint, s * lx, ly + 0.062, frontZ + 0.016, 0, s * 0.16);
      trim.tube(0.035, 0.03, C.steel, s * (lx + 0.04), low, nose);   // fog lamp
    }

    // ---- tail: lamp units, boot line, plate, bumper step, exhaust
    const back = rearZ - 0.002, ty = S.tailY, tx = at(rearZ).hw - 0.2;
    for (const s of [-1, 1]) {
      trim.box(0.36, 0.17, 0.03, C.black, s * tx, ty, back);
      tail.box(0.32, 0.075, 0.03, C.paint, s * tx, ty + 0.034, back - 0.012).box(0.1, 0.06, 0.03, C.paint, s * (tx + 0.11), ty - 0.036, back - 0.012);
      tail.box(0.02, 0.1, 0.12, C.paint, s * (at(rearZ + 0.09).hw - 0.006), ty, rearZ + 0.09);   // wraps round the corner
      trim.box(0.09, 0.035, 0.02, C.amber, s * (tx - 0.06), ty - 0.045, back - 0.014);
    }
    trim.box(0.42, 0.14, 0.012, C.chrome, 0, ty - 0.14, back - 0.006).box(0.38, 0.11, 0.012, C.plate, 0, ty - 0.14, back - 0.012)
      .box(0.24, 0.035, 0.012, C.dark, 0, ty - 0.14, back - 0.016);
    trim.box(t.W * 0.8, 0.13, 0.08, C.dark, 0, S.sill + 0.1, rearZ + 0.01).box(t.W * 0.5, 0.018, 0.02, C.chrome, 0, S.sill + 0.17, back - 0.03);
    for (const s of kind === 'van' ? [-1] : [-1, 1]) trim.tube(0.052, 0.14, C.chrome, s * 0.52, S.sill + 0.01, rearZ + 0.02).tube(0.036, 0.145, C.black, s * 0.52, S.sill + 0.01, rearZ + 0.018);
    if (kind === 'van') { // twin rear doors
      trim.box(0.014, cab.y2 - S.sill - 0.3, 0.008, C.seam, 0, (cab.y2 + S.sill) / 2, back - 0.002);
      for (const s of [-1, 1]) trim.box(0.14, 0.03, 0.025, C.chrome, s * 0.14, ty + 0.06, back - 0.012);
    } else trim.box(tx * 2 - 0.4, 0.012, 0.008, C.seam, 0, ty + 0.11, back);

    // ---- extras per vehicle
    if (key === 'police' || key === 'airportPolice') {
      for (const s of [-1, 1]) trim.box(0.06, 0.34, 0.07, C.black, s * 0.36, low + 0.14, nose + 0.11).box(0.06, 0.05, 0.16, C.black, s * 0.36, low + 0.1, nose + 0.05);
      for (const y of [low + 0.08, low + 0.24]) trim.box(0.86, 0.05, 0.05, C.black, 0, y, nose + 0.13);   // push bar
      const mx = beltW(cab.z0 - 0.04), y = deck(cab.z0) + 0.2;
      trim.tube(0.06, 0.09, C.chrome, mx + 0.05, y, cab.z0 - 0.06).tube(0.048, 0.01, C.plate, mx + 0.05, y, cab.z0 - 0.01);   // spotlight
    }
    if (key === 'police' || key === 'airportPolice' || key === 'taxi') trim.bar([0.3, cab.y2, cab.z2 + 0.12], [0.3, cab.y2 + 0.34, cab.z2 - 0.06], 0.012, 0.012, C.black);
    if (key === 'van') for (const s of [-1, 1]) {
      trim.box(0.045, 0.04, 2.6, C.steel, s * (topW - 0.1), cab.y2 + 0.09, -1.0);
      for (const z of [0.2, -1.0, -2.2]) trim.box(0.05, 0.08, 0.06, C.dark, s * (topW - 0.1), cab.y2 + 0.045, z);
    }
    if (key === 'swat') {
      trim.box(0.7, 0.07, 0.9, C.dark, 0, cab.y2 + 0.05, -0.9);
      for (const s of [-1, 1]) {
        trim.box(0.14, 0.05, 2.6, C.steel, s * (H - 0.05), 0.36, -0.1);   // running boards
        for (let i = -1; i <= 1; i++) trim.box(0.012, 0.1, 0.34, C.black, s * ((beltW(-1) + topW) / 2 + 0.03), 1.75, -1.1 + i * 0.55);   // gun ports
      }
    }

    if (kind === 'sports') {
      trim.box(t.W * 0.66, 0.025, 0.14, C.black, 0, at(rearZ + 0.1).deck + 0.04, rearZ + 0.1, 0.12);   // lip spoiler
      for (const s of [-1, 1]) trim.box(0.02, 0.2, 0.42, C.black, s * (at(-0.85).hw + 0.002), 0.54, -0.85, -0.12);   // side intakes
    }
    if (kind === 'suv') for (const s of [-1, 1]) {
      trim.box(0.045, 0.04, 2.3, C.steel, s * (topW - 0.12), cab.y2 + 0.1, -0.8);
      for (const z of [0.2, -0.8, -1.8]) trim.box(0.05, 0.08, 0.06, C.dark, s * (topW - 0.12), cab.y2 + 0.055, z);
    }

    const out = {
      body: body.geometry(), gh, glass: glass(T), trim: trim.geometry(), head: head.geometry(), tail: tail.geometry(),
      rev: [tx - 0.08, ty - 0.036, back - 0.02], kit: true,
    };
    geoCache.set(id, out);
    return out;
  }

  // ---- wheels: tyre with rounded shoulders and tread grooves, rim lip and spokes, brake disc and caliper.
  // Axle along x, outer face +x (the game turns the left-hand wheels round).
  const RIMS = { sports: [5, true], rareCoupe: [5, true], sedan: [10, false], taxi: [10, false], suv: [6, true], van: [6, false], police: [0, false], airportPolice: [0, false], swat: [0, false] };
  function wheelGeo(T, r, key) {
    const [spokes, twin] = RIMS[key] || RIMS.sedan, id = r + ':' + spokes + ':' + twin;
    if (wheelCache.has(id)) return wheelCache.get(id);
    const kit = Kit(T), W = 0.26, rim = r * 0.68;
    const ring = (profile, c, seg = 28) => { // profile: [radius, x]
      const g = new T.LatheGeometry(profile.map(([a, x]) => new T.Vector2(a, x)), seg); g.rotateZ(-Math.PI / 2); kit.add(g, c);
    };
    ring([[rim, -W / 2 + 0.015], [r * 0.9, -W / 2], [r * 0.975, -W / 2 + 0.025], [r, -W / 2 + 0.055]], C.wall);
    ring([[r, -W / 2 + 0.055], [r, -0.045]], C.rubber); ring([[r, -0.045], [r - 0.012, -0.035], [r, -0.025]], C.tread);
    ring([[r, -0.025], [r, 0.025]], C.rubber); ring([[r, 0.025], [r - 0.012, 0.035], [r, 0.045]], C.tread);
    ring([[r, 0.045], [r, W / 2 - 0.055]], C.rubber);
    ring([[r, W / 2 - 0.055], [r * 0.975, W / 2 - 0.025], [r * 0.9, W / 2], [rim, W / 2 - 0.015]], C.wall);
    ring([[rim, W / 2 - 0.015], [rim * 0.97, W / 2 + 0.004], [rim * 0.88, W / 2 - 0.012], [rim * 0.86, 0.04]], C.chrome);
    ring([[rim * 0.86, 0.04], [0.01, 0.04]], C.black);
    kit.tube(rim * 0.7, 0.025, C.steel, 0.06, 0, 0, 18, 'x');                       // brake disc
    kit.box(0.04, rim * 0.36, rim * 0.62, C.red, 0.08, rim * 0.5, -rim * 0.18, -0.35);   // caliper
    if (spokes) {
      for (let i = 0; i < spokes; i++) {
        const a = i / spokes * Math.PI * 2;
        for (const off of twin ? [-0.11, 0.11] : [0]) {
          const g = new T.BoxGeometry(0.028, rim * 0.74, r * (spokes > 6 ? 0.07 : 0.085));
          g.translate(0, rim * 0.52, 0); g.rotateX(a + off); kit.add(g, C.chrome, W / 2 - 0.028);
        }
      }
    } else { // police / SWAT: steel wheel with vent holes
      kit.tube(rim * 0.87, 0.02, C.dark, W / 2 - 0.035, 0, 0, 20, 'x');
      for (let i = 0; i < 8; i++) { const a = i / 8 * Math.PI * 2; kit.tube(rim * 0.1, 0.022, C.black, W / 2 - 0.033, Math.cos(a) * rim * 0.62, Math.sin(a) * rim * 0.62, 8, 'x'); }
      kit.tube(rim * 0.4, 0.03, C.chrome, W / 2 - 0.02, 0, 0, 16, 'x');
    }
    kit.tube(rim * 0.24, 0.04, C.chrome, W / 2 - 0.012, 0, 0, 12, 'x').tube(rim * 0.1, 0.012, C.dark, W / 2 + 0.01, 0, 0, 8, 'x');
    for (let i = 0; i < 5; i++) { const a = i / 5 * Math.PI * 2; kit.tube(0.012, 0.016, C.steel, W / 2 + 0.008, Math.cos(a) * rim * 0.17, Math.sin(a) * rim * 0.17, 6, 'x'); }
    const g = kit.geometry();
    wheelCache.set(id, g);
    return g;
  }

  function wheelMat(T) {
    return wheelMaterial || (wheelMaterial = new T.MeshStandardMaterial({ vertexColors: true, roughness: 0.5, metalness: 0.35, envMapIntensity: 0.6 }));
  }

  window.VCCarKit = { geos, wheelGeo, wheelMat };
})();
