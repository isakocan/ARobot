// Örtme simülasyonu: oda, robot kamerası (Theta ön görüşüyle aynı iç parametreler), yaratık, sabit küpler.
// Gerçek dünya katman 0, sanal nesneler katman 1. Canlı görünüm iki katmanı z-tamponla birlikte çizer
// (= doğru örtme). Kayıt her kare için ayrı geçişleri sunucuya yollar; MiDaS ve kurallar analiz.py'de.
import * as THREE from "three";

// ---------------------------------------------------------------- kamera (hat.FRONT_CAM ile aynı)
export const W = 640, H = 380, FOV_H = 95, EGIM = -4, H_KAM = 0.1721, FPS = 15;
const VFOV = (2 * Math.atan(Math.tan((FOV_H / 2) * Math.PI / 180) * H / W) * 180) / Math.PI;
const D2R = Math.PI / 180;

// ---------------------------------------------------------------- dokular (prosedürel)
function rnd(seed) { let s = seed >>> 0; return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296); }

function doku(boy, ciz, tekrar = [1, 1]) {
  const c = document.createElement("canvas"); c.width = c.height = boy;
  const g = c.getContext("2d"); ciz(g, boy);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(...tekrar); t.anisotropy = 8;
  return t;
}

function mozaik(g, n) { // benekli mozaik zemin
  const r = rnd(7);
  g.fillStyle = "#8d9592"; g.fillRect(0, 0, n, n);
  for (let k = 0; k < 9000; k++) {
    const v = r();
    g.fillStyle = v < 0.45 ? `rgba(70,76,74,${0.35 + r() * 0.4})` : v < 0.85 ? `rgba(190,196,192,${0.3 + r() * 0.4})` : `rgba(120,110,95,0.5)`;
    const s = 1 + r() * 3.5; g.fillRect(r() * n, r() * n, s, s);
  }
  for (let k = 0; k < 40; k++) { // geniş lekeler
    g.fillStyle = `rgba(${r() < 0.5 ? "60,66,64" : "210,214,210"},0.05)`;
    g.beginPath(); g.arc(r() * n, r() * n, 30 + r() * 120, 0, 7); g.fill();
  }
  g.strokeStyle = "rgba(60,64,62,0.55)"; g.lineWidth = 2; g.strokeRect(1, 1, n - 2, n - 2); // derz
}

function boya(renk, gurultu = 10, seed = 3) {
  return (g, n) => {
    const r = rnd(seed); g.fillStyle = renk; g.fillRect(0, 0, n, n);
    for (let k = 0; k < 2500; k++) { g.fillStyle = `rgba(${r() < 0.5 ? "0,0,0" : "255,255,255"},${(r() * gurultu) / 255})`; g.fillRect(r() * n, r() * n, 2 + r() * 6, 2 + r() * 6); }
  };
}

function kontrplak(g, n) {
  const r = rnd(11); g.fillStyle = "#cdb48c"; g.fillRect(0, 0, n, n);
  for (let k = 0; k < 160; k++) {
    g.strokeStyle = `rgba(${120 + r() * 40},${90 + r() * 30},${55 + r() * 20},${0.15 + r() * 0.25})`; g.lineWidth = 1 + r() * 2;
    g.beginPath(); let y = r() * n; g.moveTo(0, y);
    for (let x = 0; x <= n; x += 32) { y += (r() - 0.5) * 6; g.lineTo(x, y); } g.stroke();
  }
  g.fillStyle = "rgba(90,90,90,0.8)"; g.fillRect(0, n * 0.82, n, 6); // boru/ray
}

function karton(g, n) {
  boya("#b98b58", 14, 21)(g, n);
  g.fillStyle = "rgba(220,200,160,0.75)"; g.fillRect(n * 0.45, 0, n * 0.1, n); // bant
  g.fillStyle = "rgba(40,30,20,0.6)"; g.font = `${n / 10}px sans-serif`; g.fillText("FRAGILE", n * 0.1, n * 0.3);
}

function aruco(g, n) {
  g.fillStyle = "#fff"; g.fillRect(0, 0, n, n); g.fillStyle = "#000"; g.fillRect(n * 0.1, n * 0.1, n * 0.8, n * 0.8);
  const r = rnd(5); g.fillStyle = "#fff";
  for (let a = 0; a < 4; a++) for (let b = 0; b < 4; b++) if (r() < 0.5) g.fillRect(n * (0.2 + a * 0.15), n * (0.2 + b * 0.15), n * 0.15, n * 0.15);
}

function duvar(g, n) {
  boya("#dfe3e1", 8, 31)(g, n);
  const gr = g.createLinearGradient(0, 0, 0, n); gr.addColorStop(0, "rgba(255,255,255,0.25)"); gr.addColorStop(1, "rgba(0,0,0,0.08)");
  g.fillStyle = gr; g.fillRect(0, 0, n, n);
  g.fillStyle = "#3a3e42"; g.fillRect(0, n * 0.955, n, n * 0.045); // süpürgelik
}

// ---------------------------------------------------------------- dünya
export const KIM = { zemin: 1, duvar: 2, tavan: 3, sandik: 4, koli: 5, kova: 6, forklift: 7, araba: 8, masa: 9, dolap: 10, kasa: 11, kanepe: 12, kedi: 13 };
export const SANAL_KIM = { yaratik: 1, kup1: 2, kup2: 3 };

function mesh(geo, mat, kim, katman = 0) {
  const m = new THREE.Mesh(geo, mat); m.userData.kim = kim; m.castShadow = m.receiveShadow = true;
  m.layers.set(katman); return m;
}

export function dunyaKur(ad = "ilk") {
  const sahne = new THREE.Scene();
  sahne.background = new THREE.Color("#cfd4d3");
  const std = (o) => new THREE.MeshStandardMaterial({ roughness: 0.85, metalness: 0.0, ...o });
  const engeller = []; // kuşbakışı harita için ayak izleri

  // zemin, duvarlar, tavan: oda x [-4.5, 4.5], z [-4.5, 3.5]
  const zemin = mesh(new THREE.PlaneGeometry(9, 8), std({ map: doku(1024, mozaik, [4.5, 4]) }), KIM.zemin);
  zemin.rotation.x = -Math.PI / 2; zemin.position.set(0, 0, -0.5); sahne.add(zemin);
  const dm = std({ map: doku(512, duvar, [3, 1]) });
  for (const [x, z, ry, en] of [[0, -4.5, 0, 9], [0, 3.5, Math.PI, 9], [-4.5, -0.5, Math.PI / 2, 8], [4.5, -0.5, -Math.PI / 2, 8]]) {
    const d = mesh(new THREE.PlaneGeometry(en, 2.8), dm, KIM.duvar); d.position.set(x, 1.4, z); d.rotation.y = ry; sahne.add(d);
  }
  const tavan = mesh(new THREE.PlaneGeometry(9, 8), std({ color: "#eef0ef" }), KIM.tavan);
  tavan.rotation.x = Math.PI / 2; tavan.position.set(0, 2.8, -0.5); sahne.add(tavan);
  for (const [x, z] of [[-2, -2], [2, -2], [-2, 1.5], [2, 1.5]]) {
    const l = mesh(new THREE.PlaneGeometry(1.2, 0.3), new THREE.MeshBasicMaterial({ color: "#ffffff" }), KIM.tavan);
    l.rotation.x = Math.PI / 2; l.position.set(x, 2.79, z); sahne.add(l);
  }
  // kapı (arka duvar)
  const kapi = mesh(new THREE.PlaneGeometry(1.0, 2.1), std({ color: "#2f3d63" }), KIM.duvar); kapi.position.set(-1.0, 1.05, -4.49); sahne.add(kapi);

  // sandık: büyük düz kontrplak yüz (ArUco M0 burada), ön yüzü z = -2.0
  const sandik = new THREE.Group();
  const sm = [std({ color: "#b99c74" }), std({ color: "#b99c74" }), std({ color: "#c8b08a" }), std({ color: "#b99c74" }),
    std({ map: doku(1024, kontrplak) }), std({ color: "#b99c74" })];
  const sg = mesh(new THREE.BoxGeometry(1.8, 1.1, 1.0), sm, KIM.sandik); sandik.add(sg);
  const ar = mesh(new THREE.PlaneGeometry(0.18, 0.18), std({ map: doku(256, aruco) }), KIM.sandik); ar.position.set(0, -0.07, 0.501); sandik.add(ar);
  sandik.position.set(0, 0.55, -2.5); sahne.add(sandik);
  engeller.push({ ad: "sandık", tip: "kutu", x: 0, z: -2.5, w: 1.8, d: 1.0 });

  const koli = mesh(new THREE.BoxGeometry(0.55, 0.45, 0.5), std({ map: doku(512, karton) }), KIM.koli); koli.position.set(1.3, 0.225, -2.25); sahne.add(koli);
  engeller.push({ ad: "koli", tip: "kutu", x: 1.3, z: -2.25, w: 0.55, d: 0.5 });
  const kova = mesh(new THREE.CylinderGeometry(0.17, 0.14, 0.4, 32), std({ color: "#f2f2f0", roughness: 0.5 }), KIM.kova); kova.position.set(1.95, 0.2, -2.1); sahne.add(kova);
  engeller.push({ ad: "kova", tip: "daire", x: 1.95, z: -2.1, r: 0.17 });

  // forklift benzeri istif makinesi: turuncu taban, siyah direk, çatallar
  const fk = new THREE.Group();
  const turuncu = std({ map: doku(256, boya("#e2531e", 12, 41)), roughness: 0.6 });
  const siyah = std({ color: "#25282c", roughness: 0.7 });
  const taban = mesh(new THREE.BoxGeometry(0.75, 0.34, 0.6), turuncu, KIM.forklift); taban.position.set(0, 0.2, -0.15); fk.add(taban);
  const etek = mesh(new THREE.BoxGeometry(0.75, 0.06, 0.6), siyah, KIM.forklift); etek.position.set(0, 0.03, -0.15); fk.add(etek);
  const direk = mesh(new THREE.BoxGeometry(0.24, 1.9, 0.18), siyah, KIM.forklift); direk.position.set(0, 0.95, -0.5); fk.add(direk);
  for (const sx of [-0.25, 0.25]) { const c = mesh(new THREE.BoxGeometry(0.1, 0.07, 0.75), siyah, KIM.forklift); c.position.set(sx, 0.035, 0.5); fk.add(c); }
  fk.position.set(-2.3, 0, -0.4); fk.rotation.y = 0.35; sahne.add(fk);
  engeller.push({ ad: "forklift", tip: "kutu", x: -2.3, z: -0.4, w: 0.75, d: 1.3, ry: 0.35 });

  // araba: koyu gövde + tekerlekler
  const ar2 = new THREE.Group();
  const govde = mesh(new THREE.BoxGeometry(0.95, 0.3, 0.55), std({ color: "#3b4048" }), KIM.araba); govde.position.y = 0.3; ar2.add(govde);
  const ust = mesh(new THREE.BoxGeometry(0.5, 0.25, 0.4), std({ color: "#55595f" }), KIM.araba); ust.position.set(0.1, 0.55, 0); ar2.add(ust);
  for (const [x, z] of [[-0.35, -0.3], [0.35, -0.3], [-0.35, 0.3], [0.35, 0.3]]) {
    const t = mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.08, 24), siyah, KIM.araba); t.rotation.x = Math.PI / 2; t.position.set(x, 0.13, z); ar2.add(t);
  }
  ar2.position.set(3.0, 0, 0.6); ar2.rotation.y = -0.5; sahne.add(ar2);
  engeller.push({ ad: "araba", tip: "kutu", x: 3.0, z: 0.6, w: 0.95, d: 0.7, ry: -0.5 });

  // masa: ince bacaklar (ince eşya testi)
  const masa = new THREE.Group(); const beyaz = std({ color: "#e9ecea" });
  const ust2 = mesh(new THREE.BoxGeometry(1.4, 0.04, 0.7), beyaz, KIM.masa); ust2.position.y = 0.75; masa.add(ust2);
  for (const [x, z] of [[-0.66, -0.31], [0.66, -0.31], [-0.66, 0.31], [0.66, 0.31]]) { const b = mesh(new THREE.BoxGeometry(0.04, 0.73, 0.04), beyaz, KIM.masa); b.position.set(x, 0.365, z); masa.add(b); }
  masa.position.set(-3.6, 0, 1.6); masa.rotation.y = Math.PI / 2; sahne.add(masa);
  engeller.push({ ad: "masa", tip: "kutu", x: -3.6, z: 1.6, w: 0.7, d: 1.4 });

  // plastik kasa: dön-bak senaryosunda yaratık arkasına saklanır (0,6 x 0,35 x 0,45 m)
  const kasa = mesh(new THREE.BoxGeometry(0.6, 0.35, 0.45), std({ map: doku(256, boya("#2f6fb0", 18, 51)), roughness: 0.55 }), KIM.kasa);
  kasa.position.set(1.5, 0.175, 0.9); sahne.add(kasa);
  engeller.push({ ad: "kasa", tip: "kutu", x: 1.5, z: 0.9, w: 0.6, d: 0.45 });

  // dolap (arka duvar önü, sandığın solunda)
  const dolap = mesh(new THREE.BoxGeometry(1.2, 1.6, 0.5), std({ color: "#5d646b" }), KIM.dolap); dolap.position.set(-2.4, 0.8, -4.2); sahne.add(dolap);
  engeller.push({ ad: "dolap", tip: "kutu", x: -2.4, z: -4.2, w: 1.2, d: 0.5 });

  // ışık (iki katmanda da)
  const hemi = new THREE.HemisphereLight("#ffffff", "#8a8f8c", 1.1);
  const gun = new THREE.DirectionalLight("#ffffff", 1.6); gun.position.set(1.5, 5, 2.0); gun.castShadow = true;
  gun.shadow.mapSize.set(2048, 2048); Object.assign(gun.shadow.camera, { left: -6, right: 6, top: 6, bottom: -6, near: 0.5, far: 15 }); gun.shadow.radius = 4;
  const nok = new THREE.PointLight("#ffffff", 6, 9); nok.position.set(-1.5, 2.6, -1.0);
  for (const l of [hemi, gun, nok]) { l.layers.enableAll(); sahne.add(l); }

  // eşya senaryosu: altı 10 cm boş kanepe ve yürüyen kedi (gerçek, hareketli)
  let kedi = null;
  if (ad === "esya" || ad === "acik") {
    const kumas = std({ map: doku(256, boya("#7a4f3a", 14, 61)), roughness: 0.9 });
    const kp = new THREE.Group();
    const oturak = mesh(new THREE.BoxGeometry(1.6, 0.35, 0.75), kumas, KIM.kanepe); oturak.position.y = 0.275; kp.add(oturak);
    const sirt = mesh(new THREE.BoxGeometry(1.6, 0.4, 0.2), kumas, KIM.kanepe); sirt.position.set(0, 0.65, -0.275); kp.add(sirt);
    for (const sx of [-1, 1]) { const k = mesh(new THREE.BoxGeometry(0.18, 0.25, 0.75), kumas, KIM.kanepe); k.position.set(sx * 0.71, 0.575, 0); kp.add(k); }
    const ayakM = std({ color: "#2a211c" });
    for (const [x, z] of [[-0.74, -0.33], [0.74, -0.33], [-0.74, 0.33], [0.74, 0.33]]) { const a = mesh(new THREE.BoxGeometry(0.05, 0.1, 0.05), ayakM, KIM.kanepe); a.position.set(x, 0.05, z); kp.add(a); }
    kp.position.set(-0.2, 0, 0.925); sahne.add(kp);
    engeller.push({ ad: "kanepe", tip: "kutu", x: -0.2, z: 0.925, w: 1.6, d: 0.75 });
    const tuy = std({ map: doku(256, boya("#8c8378", 16, 71)), roughness: 0.95 });
    kedi = new THREE.Group();
    const gv = mesh(new THREE.BoxGeometry(0.36, 0.14, 0.14), tuy, KIM.kedi); gv.position.y = 0.17; kedi.add(gv);
    const bs = mesh(new THREE.BoxGeometry(0.1, 0.1, 0.1), tuy, KIM.kedi); bs.position.set(0.21, 0.25, 0); kedi.add(bs);
    const kk = mesh(new THREE.BoxGeometry(0.2, 0.03, 0.03), tuy, KIM.kedi); kk.position.set(-0.26, 0.24, 0); kk.rotation.z = 0.6; kedi.add(kk);
    for (const [x, z] of [[-0.13, -0.05], [0.13, -0.05], [-0.13, 0.05], [0.13, 0.05]]) { const b = mesh(new THREE.BoxGeometry(0.03, 0.1, 0.03), tuy, KIM.kedi); b.position.set(x, 0.05, z); kedi.add(b); }
    kedi.position.set(-3, 0, 2.0); if (ad === "esya") sahne.add(kedi); else kedi = null;
  }

  // sanal nesneler (katman 1)
  const yaratik = yaratikKur(); sahne.add(yaratik);
  const kup = (renk, kim, x, z) => { const m = mesh(new THREE.BoxGeometry(0.26, 0.26, 0.26), std({ color: renk, roughness: 0.5 }), kim, 1); m.position.set(x, 0.13, z); sahne.add(m); return m; };
  const kup1 = kup("#0b9ef5", SANAL_KIM.kup1, 0.2, -1.6);  // sandığın 40 cm önünde
  const kup2 = kup("#9948ec", SANAL_KIM.kup2, 0.4, -0.5);  // açık alanda
  if (ad === "acik") { kup1.position.set(0.0, 0.13, 2.1); kup2.position.set(1.5, 0.13, 1.8); } // yere bırakılan eşyalar
  return { sahne, yaratik, kup1, kup2, engeller, kedi };
}

// ---------------------------------------------------------------- yaratık (~25 cm, dört ayaklı)
function yaratikKur() {
  const g = new THREE.Group();
  const yesil = new THREE.MeshStandardMaterial({ color: "#6cc23a", roughness: 0.6 });
  const koyu = new THREE.MeshStandardMaterial({ color: "#2f6b1d", roughness: 0.7 });
  const goz = new THREE.MeshBasicMaterial({ color: "#ffd23a" });
  const el = (r, s, mat, p) => { const m = mesh(new THREE.SphereGeometry(r, 20, 14), mat, SANAL_KIM.yaratik, 1); m.scale.set(...s); m.position.set(...p); g.add(m); return m; };
  el(1, [0.068, 0.06, 0.14], yesil, [0, 0.15, 0]);
  el(1, [0.05, 0.03, 0.11], koyu, [0, 0.125, 0.01]);
  el(1, [0.052, 0.048, 0.06], yesil, [0, 0.205, 0.15]);
  el(1, [0.028, 0.026, 0.04], koyu, [0, 0.19, 0.205]);
  for (const sx of [-1, 1]) el(1, [0.011, 0.011, 0.008], goz, [0.026 * sx, 0.218, 0.198]);
  const kuyruk = mesh(new THREE.ConeGeometry(0.014, 0.13, 8), koyu, SANAL_KIM.yaratik, 1);
  kuyruk.position.set(0, 0.19, -0.18); kuyruk.rotation.x = -2.0; g.add(kuyruk);
  g.userData.bacaklar = [];
  for (const [x, z, faz] of [[-0.05, 0.095, 0], [0.05, -0.095, 0], [0.05, 0.095, 0.5], [-0.05, -0.095, 0.5]]) {
    const kalca = new THREE.Group(); kalca.position.set(x, 0.135, z); g.add(kalca);
    const ust = mesh(new THREE.CylinderGeometry(0.017, 0.013, 0.08, 8), koyu, SANAL_KIM.yaratik, 1); ust.position.y = -0.04; kalca.add(ust);
    const diz = new THREE.Group(); diz.position.y = -0.08; kalca.add(diz);
    const alt = mesh(new THREE.CylinderGeometry(0.012, 0.01, 0.065, 8), koyu, SANAL_KIM.yaratik, 1); alt.position.y = -0.032; diz.add(alt);
    const ayak = el(1, [0.017, 0.012, 0.022], koyu, [0, 0, 0]); g.remove(ayak); ayak.position.set(0, -0.062, 0.005); diz.add(ayak);
    g.userData.bacaklar.push({ kalca, diz, faz });
  }
  return g;
}

export function yaratikPozla(y, d) {
  y.position.set(d.x, 0, d.z); y.rotation.y = d.yon;
  const c = 0.24;
  for (const b of y.userData.bacaklar) {
    const f = 2 * Math.PI * (d.s / c + b.faz);
    b.kalca.rotation.x = d.yuruyor ? 0.45 * Math.sin(f) : 0;
    b.diz.rotation.x = d.yuruyor ? -0.35 * Math.max(0, Math.cos(f)) - 0.12 : -0.12;
  }
}

// ---------------------------------------------------------------- senaryo
// Robot kızaklı: yerinde döner, düz gider. Yön açısı th: ileri = (-sin th, -cos th) (three.js kamerası).
const ileri = (th) => [-Math.sin(th), -Math.cos(th)];
const yonAci = (dx, dz) => Math.atan2(-dx, -dz);
const yaratikYon = (dx, dz) => Math.atan2(dx, dz); // yaratık modeli +z'ye bakar

function robotPlani() {
  const V = 0.35, DON = 60 * D2R;
  const A = [-1.1, 1.0], F = [-2.3, -0.4];
  const thA = yonAci(F[0] - A[0], F[1] - A[1]);
  const k = [{ t: 0, x: A[0], z: A[1], th: thA }];
  const son = () => k[k.length - 1];
  const bekle = (sn) => k.push({ ...son(), t: son().t + sn });
  const don = (th) => { let d = th - son().th; d = Math.atan2(Math.sin(d), Math.cos(d)); k.push({ ...son(), t: son().t + Math.abs(d) / DON, th: son().th + d }); };
  const git = (x, z) => { don(yonAci(x - son().x, z - son().z)); const L = Math.hypot(x - son().x, z - son().z); k.push({ ...son(), t: son().t + L / V, x, z }); };
  bekle(11);                       // A: forklift sahnesi, robot duruyor
  git(-0.3, 0.2); don(0); bekle(11); // C: sandık önü, robot duruyor
  git(2.2, -0.6); git(3.0, -3.2); don(90 * D2R); bekle(3); // B: sandığın yanından arkasına
  return { k, A, F };
}

function aradeger(k, t) {
  if (t <= k[0].t) return k[0];
  for (let i = 1; i < k.length; i++) if (t <= k[i].t) {
    const a = k[i - 1], b = k[i], u = (t - a.t) / Math.max(b.t - a.t, 1e-6);
    return { x: a.x + (b.x - a.x) * u, z: a.z + (b.z - a.z) * u, th: a.th + (b.th - a.th) * u };
  }
  return k[k.length - 1];
}

function yaratikPlani(rp) {
  // her durak: robot dururken açık zeminden eşya arkasına git, bekle, geri dön
  const V = 0.4, DON = 200 * D2R;
  const { A, F } = rp;
  const thA = yonAci(F[0] - A[0], F[1] - A[1]); const fA = ileri(thA); const rA = [Math.cos(thA), -Math.sin(thA)];
  const u = Math.hypot(F[0] - A[0], F[1] - A[1]);
  const W0A = [A[0] + 1.35 * fA[0] + 0.75 * rA[0], A[1] + 1.35 * fA[1] + 0.75 * rA[1]];
  const W1A = [F[0] + 1.0 * (F[0] - A[0]) / u, F[1] + 1.0 * (F[1] - A[1]) / u];
  const W0C = [2.0, -1.0], W1C = [0.5, -3.4];
  const k = [{ t: 0, x: W0A[0], z: W0A[1], yon: yaratikYon(W1A[0] - W0A[0], W1A[1] - W0A[1]), s: 0, yuruyor: false }];
  const son = () => k[k.length - 1];
  const bekle = (t) => k.push({ ...son(), t: Math.max(t, son().t), yuruyor: false });
  const don = (yon) => { let d = yon - son().yon; d = Math.atan2(Math.sin(d), Math.cos(d)); k.push({ ...son(), t: son().t + Math.abs(d) / DON + 0.05, yon: son().yon + d, yuruyor: false }); };
  const git = (x, z) => { don(yaratikYon(x - son().x, z - son().z)); const L = Math.hypot(x - son().x, z - son().z); k.push({ ...son(), t: son().t + L / V, x, z, s: son().s + L, yuruyor: true }); };
  bekle(0.6); git(...W1A); bekle(son().t + 1.2); git(...W0A);
  // C durağına geç (robot 16 sn civarı C'de duruyor)
  bekle(Math.max(son().t, 11.5)); git(...W0C); bekle(17.0); git(...W1C); bekle(son().t + 1.2); git(...W0C);
  // sonra açık alanda bekler (B'de robot sandığın arkasına gider)
  return { k, W0A, W1A, W0C, W1C };
}

function yaratikAradeger(k, t) {
  if (t <= k[0].t) return k[0];
  for (let i = 1; i < k.length; i++) if (t <= k[i].t) {
    const a = k[i - 1], b = k[i], u = (t - a.t) / Math.max(b.t - a.t, 1e-6);
    return { x: a.x + (b.x - a.x) * u, z: a.z + (b.z - a.z) * u, yon: a.yon + (b.yon - a.yon) * u, s: a.s + (b.s - a.s) * u, yuruyor: b.yuruyor };
  }
  return { ...k[k.length - 1], yuruyor: false };
}

// Dön-bak: robot kasaya bakıyor, yaratık kasanın arkasına girip yan durur (kuyruğu dışarıda).
// Robot yana gidip kasaya başka açıdan bakar, geri gelip aynı yerden aynı yöne tekrar bakar.
function donBakPlani() {
  const V = 0.35, DON = 60 * D2R;
  const P = [1.5, 2.4];
  const k = [{ t: 0, x: P[0], z: P[1], th: 0 }];
  const son = () => k[k.length - 1];
  const bekle = (sn) => k.push({ ...son(), t: son().t + sn });
  const don = (th) => { let d = th - son().th; d = Math.atan2(Math.sin(d), Math.cos(d)); k.push({ ...son(), t: son().t + Math.abs(d) / DON, th: son().th + d }); };
  const git = (x, z) => { don(yonAci(x - son().x, z - son().z)); const L = Math.hypot(x - son().x, z - son().z); k.push({ ...son(), t: son().t + L / V, x, z }); };
  bekle(6.5);                                   // 1. bakış
  const t1 = son().t;
  git(0.1, 2.4); git(0.1, 1.3); don(yonAci(1.5 - 0.1, 0.9 - 1.3)); bekle(2.5); // yandan bakış
  const t2 = son().t;
  git(0.1, 2.4); git(P[0], P[1]); don(0); bekle(4); // aynı yere dön, aynı yöne bak
  const t3 = son().t - 4;
  const Y0 = [2.6, 1.7], Y1 = [1.88, 0.42];
  const yk = [{ t: 0, x: Y0[0], z: Y0[1], yon: yaratikYon(Y1[0] - Y0[0], Y1[1] - Y0[1]), s: 0, yuruyor: false }];
  const L = Math.hypot(Y1[0] - Y0[0], Y1[1] - Y0[1]);
  yk.push({ ...yk[0], t: 0.5 }); yk.push({ ...yk[1], t: 0.5 + L / 0.4, x: Y1[0], z: Y1[1], s: L, yuruyor: true });
  const yonSon = yaratikYon(-1, 0); // yan durur: gövde x boyunca, kuyruk kasanın sağından dışarıda
  let d = yonSon - yk[2].yon; d = Math.atan2(Math.sin(d), Math.cos(d));
  yk.push({ ...yk[2], t: yk[2].t + Math.abs(d) / (200 * D2R) + 0.05, yon: yk[2].yon + d, yuruyor: false });
  return { k, yk, asamalar: [{ ad: "1. bakış: yaratık kasanın arkasına giriyor", t0: 0, t1: t1 }, { ad: "Robot yana gidip başka açıdan bakıyor", t0: t1, t1: t2 },
    { ad: "Geri dönüş", t0: t2, t1: t3 }, { ad: "2. bakış: aynı yer, aynı yön", t0: t3, t1: son().t }] };
}

// Eşya: robot kanepeye bakıyor. Yaratık kanepenin arkasından geçer (bacakları alttaki boşluktan görünür), sonra
// açığa çıkar. Kedi yaratığın önünden geçip durur. Robot başka yana bakarken kedi gider, robot geri bakar.
function esyaPlani() {
  const DON = 60 * D2R;
  const k = [{ t: 0, x: 0.0, z: 2.5, th: 0 }];
  const son = () => k[k.length - 1];
  const bekle = (t) => k.push({ ...son(), t });
  const don = (th) => { let d = th - son().th; d = Math.atan2(Math.sin(d), Math.cos(d)); k.push({ ...son(), t: son().t + Math.abs(d) / DON, th: son().th + d }); };
  bekle(18.5); don(75 * D2R); bekle(22.0); don(0); const tGeri = son().t; bekle(tGeri + 4);
  const yk = [{ t: 0, x: -1.5, z: 0.35, yon: yaratikYon(1, 0), s: 0, yuruyor: false }];
  const ys = () => yk[yk.length - 1];
  const ydon = (yon) => { let d = yon - ys().yon; d = Math.atan2(Math.sin(d), Math.cos(d)); yk.push({ ...ys(), t: ys().t + Math.abs(d) / (200 * D2R) + 0.05, yon: ys().yon + d, yuruyor: false }); };
  const ygit = (x, z, v = 0.35) => { ydon(yaratikYon(x - ys().x, z - ys().z)); const L = Math.hypot(x - ys().x, z - ys().z); yk.push({ ...ys(), t: ys().t + L / v, x, z, s: ys().s + L, yuruyor: true }); };
  const ybek = (t) => yk.push({ ...ys(), t, yuruyor: false });
  ybek(0.5); ygit(0.9, 0.35); ybek(9.0); ygit(0.5, 1.5); ydon(yaratikYon(-1, 0));
  const kd = [{ t: 0, x: -1.8, z: 2.0 }, { t: 13.0, x: -1.8, z: 2.0 }, { t: 17.0, x: 0.25, z: 2.0 }, { t: 18.5, x: 0.25, z: 2.0 }, { t: 21.9, x: 2.2, z: 2.0 }];
  return { k, yk, kd, asamalar: [{ ad: "Kanepe arkası: yaratığın bacakları alttan görünür", t0: 0, t1: 9.0 },
    { ad: "Yaratık açıkta, kedi önüne gelip duruyor", t0: 9.0, t1: 18.5 }, { ad: "Robot başka yana bakarken kedi gidiyor", t0: 18.5, t1: tGeri },
    { ad: "Geri bakış: kedi yok", t0: tGeri, t1: son().t }] };
}

function kediAradeger(kd, t) {
  if (t <= kd[0].t) return { ...kd[0], yuruyor: false };
  for (let i = 1; i < kd.length; i++) if (t <= kd[i].t) {
    const a = kd[i - 1], b = kd[i], u = (t - a.t) / Math.max(b.t - a.t, 1e-6);
    return { x: a.x + (b.x - a.x) * u, z: a.z + (b.z - a.z) * u, yuruyor: b.x !== a.x || b.z !== a.z };
  }
  return { ...kd[kd.length - 1], yuruyor: false };
}

// Açık zemin: yaratık yalnız açık zeminde görünür, eşyaya girip çıkar. Robot kanepeyle kasanın arasından geçip
// arkaya döner, yere bırakılan iki eşya (küpler) o noktadan kanepenin ve kasanın arkasında kalır.
function acikPlani() {
  const V = 0.35, DON = 60 * D2R;
  const k = [{ t: 0, x: 0.9, z: 2.6, th: 0 }];
  const son = () => k[k.length - 1];
  const bekle = (t) => k.push({ ...son(), t });
  const don = (th) => { let d = th - son().th; d = Math.atan2(Math.sin(d), Math.cos(d)); k.push({ ...son(), t: son().t + Math.abs(d) / DON, th: son().th + d }); };
  bekle(10.0); k.push({ ...son(), t: son().t + 2.9 / V, z: -0.3 }); const tVar = son().t; don(Math.PI - 1e-3); const tDon = son().t; bekle(30.5);
  const yk = [{ t: 0, x: -0.3, z: 0.95, yon: yaratikYon(0.5, 0.95), s: 0, yuruyor: false }];
  const ys = () => yk[yk.length - 1];
  const ydon = (yon) => { let d = yon - ys().yon; d = Math.atan2(Math.sin(d), Math.cos(d)); yk.push({ ...ys(), t: ys().t + Math.abs(d) / (200 * D2R) + 0.05, yon: ys().yon + d, yuruyor: false }); };
  const ygit = (x, z) => { ydon(yaratikYon(x - ys().x, z - ys().z)); const L = Math.hypot(x - ys().x, z - ys().z); yk.push({ ...ys(), t: ys().t + L / V, x, z, s: ys().s + L, yuruyor: true }); };
  const ybek = (t) => yk.push({ ...ys(), t, yuruyor: false });
  ybek(0.5); ygit(0.2, 1.9); ygit(1.3, 1.7); ygit(1.5, 0.9);          // kanepeden çık, açık zemin, kasaya gir
  ybek(21.5); ygit(1.3, 0.25); ybek(ys().t + 1.5); ygit(0.2, 0.8);   // kasadan arkaya çık, kanepeye gir
  return { k, yk, asamalar: [{ ad: "Yaratık kanepeden çıkıp kasaya giriyor", t0: 0, t1: 10.0 },
    { ad: "Robot eşyaların arasından geçiyor", t0: 10.0, t1: tDon }, { ad: "Arkaya bakış: eşyalar kanepe ve kasa arkasında, yaratık kasadan kanepeye", t0: tDon, t1: son().t }] };
}

export const SENARYOLAR = { ilk: "Forklift + sandık + yan bakış", donbak: "Dön-bak: aynı yere tekrar bakış", esya: "Kanepe + yürüyen kedi", acik: "Açık zemin: eşyaya gir-çık, bırakılan eşya" };

export function senaryo(ad = "ilk") {
  if (ad === "acik") {
    const p = acikPlani(); const sure = p.k[p.k.length - 1].t;
    return { ad, sure, N: Math.floor(sure * FPS), robot: (t) => aradeger(p.k, t), yaratik: (t) => yaratikAradeger(p.yk, t), asamalar: p.asamalar };
  }
  if (ad === "esya") {
    const p = esyaPlani(); const sure = p.k[p.k.length - 1].t;
    return { ad, sure, N: Math.floor(sure * FPS), robot: (t) => aradeger(p.k, t), yaratik: (t) => yaratikAradeger(p.yk, t),
      kedi: (t) => kediAradeger(p.kd, t), asamalar: p.asamalar };
  }
  if (ad === "donbak") {
    const p = donBakPlani(); const sure = p.k[p.k.length - 1].t;
    return { ad, sure, N: Math.floor(sure * FPS), robot: (t) => aradeger(p.k, t), yaratik: (t) => yaratikAradeger(p.yk, t), asamalar: p.asamalar };
  }
  const rp = robotPlani(); const yp = yaratikPlani(rp);
  const sure = rp.k[rp.k.length - 1].t;
  return {
    ad, sure, N: Math.floor(sure * FPS), robot: (t) => aradeger(rp.k, t), yaratik: (t) => yaratikAradeger(yp.k, t), rp, yp,
    asamalar: [{ ad: "Forklift arkası (robot duruyor)", t0: 0, t1: 11 }, { ad: "Sandık önü, koli/kova arkası", t0: 11, t1: rp.k[4].t },
      { ad: "Sandığın yanından arkasına", t0: rp.k[4].t, t1: sure }],
  };
}

// ---------------------------------------------------------------- kamera ve çizim geçişleri
export function kameraKur() {
  const k = new THREE.PerspectiveCamera(VFOV, W / H, 0.03, 30); k.rotation.order = "YXZ"; return k;
}
export function kameraPozla(k, r) { k.position.set(r.x, H_KAM, r.z); k.rotation.set(EGIM * D2R, r.th, 0); }

const DERINLIK = new THREE.ShaderMaterial({
  vertexShader: "varying float vz; void main(){ vec4 mv = modelViewMatrix * vec4(position,1.0); vz = -mv.z; gl_Position = projectionMatrix * mv; }",
  fragmentShader: "varying float vz; void main(){ gl_FragColor = vec4(vz, 0.0, 0.0, 1.0); }",
  side: THREE.DoubleSide,
});

export class Gecisler {
  constructor(renderer) {
    this.r = renderer;
    this.rtZ = new THREE.WebGLRenderTarget(W, H, { type: THREE.FloatType, format: THREE.RGBAFormat });
    this.rt8 = new THREE.WebGLRenderTarget(W, H, { type: THREE.UnsignedByteType, format: THREE.RGBAFormat });
    this.rtR = new THREE.WebGLRenderTarget(W, H, { type: THREE.UnsignedByteType, format: THREE.RGBAFormat });
    this.rtR.texture.colorSpace = THREE.SRGBColorSpace;
    this.kimMat = new Map();
  }
  _oku8(rt) { const b = new Uint8Array(W * H * 4); this.r.readRenderTargetPixels(rt, 0, 0, W, H, b); return b; }
  derinlik(sahne, kam, katman) {
    kam.layers.set(katman); const eski = sahne.overrideMaterial; const bg = sahne.background;
    sahne.overrideMaterial = DERINLIK; sahne.background = null;
    this.r.setRenderTarget(this.rtZ); this.r.setClearColor(0x000000, 0); this.r.clear(); this.r.render(sahne, kam);
    const f = new Float32Array(W * H * 4); this.r.readRenderTargetPixels(this.rtZ, 0, 0, W, H, f);
    sahne.overrideMaterial = eski; sahne.background = bg; this.r.setRenderTarget(null);
    const mm = new Uint16Array(W * H); for (let i = 0; i < W * H; i++) mm[i] = Math.min(65535, Math.round(f[i * 4] * 1000));
    return mm;
  }
  kimlik(sahne, kam, katman) {
    kam.layers.set(katman); const geri = []; const bg = sahne.background; sahne.background = null;
    sahne.traverse((o) => {
      if (o.isMesh && o.userData.kim !== undefined) {
        if (!this.kimMat.has(o.userData.kim)) this.kimMat.set(o.userData.kim, new THREE.MeshBasicMaterial({ color: new THREE.Color(o.userData.kim / 255, 0, 0), side: THREE.DoubleSide }));
        geri.push([o, o.material]); o.material = this.kimMat.get(o.userData.kim);
      }
    });
    const tm = this.r.toneMapping; const cs = this.r.outputColorSpace; this.r.toneMapping = THREE.NoToneMapping;
    this.r.setRenderTarget(this.rt8); this.r.setClearColor(0x000000, 0); this.r.clear(); this.r.render(sahne, kam);
    const b = this._oku8(this.rt8); this.r.setRenderTarget(null); this.r.toneMapping = tm; this.r.outputColorSpace = cs;
    for (const [o, m] of geri) o.material = m; sahne.background = bg;
    const k = new Uint8Array(W * H); for (let i = 0; i < W * H; i++) k[i] = b[i * 4]; return k;
  }
  sanalRenk(sahne, kam) {
    kam.layers.set(1); const bg = sahne.background; sahne.background = null;
    this.r.setRenderTarget(this.rtR); this.r.setClearColor(0x000000, 0); this.r.clear(); this.r.render(sahne, kam);
    const b = this._oku8(this.rtR); this.r.setRenderTarget(null); sahne.background = bg; return b;
  }
}
