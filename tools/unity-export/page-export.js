// Runs inside the game page after the world is built. Bakes the static world (scene.children[0] minus cars/peds)
// into per-tile, per-material merged meshes and exports each tile as a GLB (base64) via GLTFExporter.
window.__exportPrep = function (TILE) {
  const G = window.__vc, sc = G.scene, world = sc.children[0];
  const skip = new Set();
  for (const c of G.cars) for (const k of ['g', 'mesh', 'obj']) if (c[k]) skip.add(c[k]);
  for (const p of G.peds) for (const k of ['g', 'mesh']) if (p[k]) skip.add(p[k]);
  world.updateMatrixWorld(true);
  const tiles = new Map(); // key -> Map(matKey -> {mat, geos:[]})
  const stats = { meshes: 0, skipped: 0, verts: 0 };
  const tmpM = new THREE.Matrix4(), box = new THREE.Box3(), ctr = new THREE.Vector3();

  function walk(o) {
    if (!o.visible || skip.has(o)) return;
    if (o.isMesh) addMesh(o);
    else if (o.isPoints || o.isLine || o.isSprite) { stats.skipped++; return; }
    for (const c of o.children) walk(c);
  }

  function prepGeo(src, mat, matrix, instColor) {
    let g = src.clone();
    for (const k of Object.keys(g.attributes)) if (!['position', 'normal', 'uv', 'color'].includes(k)) g.deleteAttribute(k);
    g.morphAttributes = {};
    if (!g.index) {
      const n = g.attributes.position.count, idx = new (n > 65535 ? Uint32Array : Uint16Array)(n);
      for (let i = 0; i < n; i++) idx[i] = i;
      g.setIndex(new THREE.BufferAttribute(idx, 1));
    }
    if (!g.attributes.normal) g.computeVertexNormals();
    const needUv = !!(mat.map || mat.emissiveMap || mat.alphaMap);
    if (needUv && !g.attributes.uv) g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2));
    if (!needUv && g.attributes.uv) g.deleteAttribute('uv');
    const vc = mat.vertexColors || !!instColor;
    if (vc) {
      const n = g.attributes.position.count, out = new Float32Array(n * 3), ca = g.attributes.color;
      for (let i = 0; i < n; i++) {
        let r = 1, gg = 1, b = 1;
        if (ca && mat.vertexColors) { r = ca.getX(i); gg = ca.getY(i); b = ca.getZ(i); }
        if (instColor) { r *= instColor.r; gg *= instColor.g; b *= instColor.b; }
        out[i * 3] = r; out[i * 3 + 1] = gg; out[i * 3 + 2] = b;
      }
      g.setAttribute('color', new THREE.BufferAttribute(out, 3));
    } else if (g.attributes.color) g.deleteAttribute('color');
    for (const k of Object.keys(g.attributes)) {
      const a = g.attributes[k];
      if (a.isInterleavedBufferAttribute || !(a.array instanceof Float32Array) || a.normalized) {
        const n = a.count, s = a.itemSize, f = new Float32Array(n * s);
        for (let i = 0; i < n; i++) for (let j = 0; j < s; j++) f[i * s + j] = a.getComponent ? a.getComponent(i, j) : [a.getX(i), a.getY(i), a.getZ(i), a.getW(i)][j];
        g.setAttribute(k, new THREE.BufferAttribute(f, s));
      }
    }
    g.applyMatrix4(matrix);
    if (matrix.determinant() < 0) { const ix = g.index.array; for (let i = 0; i < ix.length; i += 3) { const t = ix[i]; ix[i] = ix[i + 2]; ix[i + 2] = t; } }
    if (!(g.index.array instanceof Uint32Array)) g.setIndex(new THREE.BufferAttribute(Uint32Array.from(g.index.array), 1));
    return g;
  }

  function push(geo, mat, vcForced) {
    geo.computeBoundingBox(); geo.boundingBox.getCenter(ctr);
    const tx = Math.floor((ctr.x + 8000) / TILE), tz = Math.floor((ctr.z + 8000) / TILE);
    const key = tx + '_' + tz;
    if (!tiles.has(key)) tiles.set(key, new Map());
    const mk = mat.uuid + (vcForced ? ':vc' : '');
    const t = tiles.get(key);
    if (!t.has(mk)) t.set(mk, { mat, vc: vcForced || mat.vertexColors, geos: [] });
    t.get(mk).geos.push(geo);
    stats.verts += geo.attributes.position.count;
  }

  function addMesh(m) {
    const mats = Array.isArray(m.material) ? m.material : [m.material];
    if (mats.some(x => x.isShaderMaterial || x.isRawShaderMaterial)) { stats.skipped++; return; }
    if (!m.geometry || !m.geometry.attributes.position) return;
    stats.meshes++;
    const parts = [];
    if (Array.isArray(m.material) && m.geometry.groups.length) {
      for (const gr of m.geometry.groups) {
        const mat = m.material[gr.materialIndex]; if (!mat || mat.visible === false) continue;
        const sub = m.geometry.clone();
        if (sub.index) sub.setIndex(new THREE.BufferAttribute(sub.index.array.slice(gr.start, gr.start + gr.count), 1));
        else { const idx = new Uint32Array(gr.count); for (let i = 0; i < gr.count; i++) idx[i] = gr.start + i; sub.setIndex(new THREE.BufferAttribute(idx, 1)); }
        sub.clearGroups(); parts.push([sub, mat]);
      }
    } else if (mats[0].visible !== false) parts.push([m.geometry, mats[0]]);
    for (const [geo, mat] of parts) {
      if (m.isInstancedMesh) {
        for (let i = 0; i < m.count; i++) {
          m.getMatrixAt(i, tmpM); tmpM.premultiply(m.matrixWorld);
          let ic = null; if (m.instanceColor) { ic = new THREE.Color(); m.getColorAt(i, ic); }
          push(prepGeo(geo, mat, tmpM, ic), mat, !!ic);
        }
      } else push(prepGeo(geo, mat, m.matrixWorld, null), mat, false);
    }
  }

  walk(world);
  window.__expTiles = tiles;
  return { tiles: [...tiles.keys()], stats };
};

window.__exportTile = async function (key) {
  const t = window.__expTiles.get(key), scene = new THREE.Scene();
  let verts = 0;
  for (const [mk, e] of t) {
    let geo = e.geos.length === 1 ? e.geos[0] : THREE.BufferGeometryUtils.mergeBufferGeometries(e.geos, false);
    if (!geo) { console.warn('merge failed', key, mk); continue; }
    let mat = e.mat;
    if (e.vc && !mat.vertexColors) { mat = mat.clone(); mat.vertexColors = true; }
    const mesh = new THREE.Mesh(geo, mat); mesh.name = mk.slice(0, 8);
    scene.add(mesh); verts += geo.attributes.position.count;
  }
  const buf = await new Promise((res, rej) => new THREE.GLTFExporter().parse(scene, res, { binary: true, maxTextureSize: 1024, onlyVisible: false }));
  scene.traverse(o => { if (o.isMesh) o.geometry.dispose(); });
  window.__expTiles.delete(key);
  const u8 = new Uint8Array(buf); let s = '';
  for (let i = 0; i < u8.length; i += 0x8000) s += String.fromCharCode.apply(null, u8.subarray(i, i + 0x8000));
  return { b64: btoa(s), verts };
};
