/**
 * Builds the original GLB artwork used by the interface.
 * Run from LibraryManagement.Web: `node scripts/generate-models.mjs`
 * Everything is procedural: no downloaded assets or third-party models.
 */
import * as THREE from 'three'
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js'
import { GLTFExporter } from 'three/examples/jsm/exporters/GLTFExporter.js'
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js'
import { mkdir, writeFile } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

// GLTFExporter only needs FileReader for reading a Blob; Node 24 already has Blob and Response.
globalThis.FileReader = class FileReader {
  readAsArrayBuffer(blob) {
    blob.arrayBuffer().then((buffer) => {
      this.result = buffer
      this.onloadend?.()
    })
  }

  readAsDataURL(blob) {
    blob.arrayBuffer().then((buffer) => {
      this.result = `data:${blob.type || 'application/octet-stream'};base64,${Buffer.from(buffer).toString('base64')}`
      this.onloadend?.()
    })
  }
}

const TAU = Math.PI * 2

function material(name, color, options = {}) {
  const mat = new THREE.MeshStandardMaterial({ color, ...options })
  mat.name = name
  return mat
}

function mesh(geometry, mat, name) {
  const item = new THREE.Mesh(geometry, mat)
  item.name = name
  return item
}

const palette = {
  leather: material('ObsidianTealLeather', '#123f3b', { roughness: 0.44, metalness: 0.18 }),
  leatherDark: material('DeepTealLeather', '#0a2526', { roughness: 0.5, metalness: 0.16 }),
  leatherRaised: material('RaisedLeather', '#19504a', { roughness: 0.38, metalness: 0.2 }),
  gold: material('AntiqueBrass', '#d4a451', { roughness: 0.23, metalness: 0.92 }),
  softGold: material('BrushedGold', '#e9c886', { roughness: 0.32, metalness: 0.86 }),
  copper: material('RoseCopper', '#c8876d', { roughness: 0.27, metalness: 0.88 }),
  paper: material('PaperCream', '#f1e0bc', { roughness: 0.82, metalness: 0.02, side: THREE.DoubleSide }),
  paperInk: material('PaperInk', '#f5e8ca', { roughness: 0.78, metalness: 0.02, side: THREE.DoubleSide }),
  gildedPage: material('GildedPageEdge', '#d6b16b', { roughness: 0.42, metalness: 0.45 }),
  silk: material('GarnetSilk', '#9a243d', { roughness: 0.42, metalness: 0.06, side: THREE.DoubleSide }),
  pearl: material('MoonPearl', '#d7f4ef', {
    roughness: 0.16,
    metalness: 0.1,
    emissive: new THREE.Color('#66e0d0'),
    emissiveIntensity: 0.55,
  }),
  moonlight: material('WarmStarlight', '#ffe3a5', {
    roughness: 0.2,
    metalness: 0.05,
    emissive: new THREE.Color('#ffc768'),
    emissiveIntensity: 0.85,
  }),
  ruby: material('GarnetGlow', '#ff6e88', {
    roughness: 0.18,
    metalness: 0.2,
    emissive: new THREE.Color('#e03458'),
    emissiveIntensity: 0.78,
  }),
  sapphire: material('SapphireGlow', '#7ca7ff', {
    roughness: 0.18,
    metalness: 0.25,
    emissive: new THREE.Color('#3e80ff'),
    emissiveIntensity: 0.7,
  }),
  ember: material('EmberSand', '#ffbd66', {
    roughness: 0.42,
    metalness: 0.15,
    emissive: new THREE.Color('#ff8a38'),
    emissiveIntensity: 0.95,
  }),
  emberDim: material('EmberDust', '#d98b4f', {
    roughness: 0.5,
    metalness: 0.05,
    emissive: new THREE.Color('#ff8a38'),
    emissiveIntensity: 0.55,
  }),
  glass: new THREE.MeshStandardMaterial({
    name: 'SmokedCrystalGlass',
    color: '#8fd6d0',
    roughness: 0.06,
    metalness: 0.05,
    transparent: true,
    opacity: 0.24,
    depthWrite: false,
    side: THREE.DoubleSide,
  }),
  lacquer: material('NightLacquer', '#0c1d31', { roughness: 0.3, metalness: 0.38 }),
  roseGoldLeaf: material('RoseGoldLeaf', '#dfa487', { roughness: 0.26, metalness: 0.88 }),
}

function buildAstralCodex() {
  const scene = new THREE.Scene()
  scene.name = 'AstralCodex'

  /* ───────────────────────────── Open book ───────────────────────────── */
  const book = new THREE.Group()
  book.name = 'BookAssembly'
  book.position.set(0, 0.06, 0)
  book.rotation.x = 0.96
  scene.add(book)

  // Leather cover, slightly thicker than the text block.
  const cover = mesh(new RoundedBoxGeometry(5.35, 0.14, 3.76, 6, 0.055), palette.leatherDark, 'LeatherCover')
  cover.position.set(0, -0.34, -0.07)
  book.add(cover)

  // Gilded page block: the visible paper edges of the closed stack.
  const textBlock = mesh(new RoundedBoxGeometry(4.9, 0.31, 3.44, 4, 0.025), palette.gildedPage, 'GildedTextBlock')
  textBlock.position.set(0, -0.13, -0.11)
  book.add(textBlock)

  // The spine is a half-visible cylinder with raised bands.
  const spine = mesh(new THREE.CylinderGeometry(0.35, 0.35, 3.76, 32, 1, true), palette.leatherRaised, 'RoundedSpine')
  spine.rotation.x = Math.PI / 2
  spine.position.set(0, -0.07, -0.07)
  book.add(spine)
  ;[-1.36, -0.54, 0.38, 1.12].forEach((z, index) => {
    const band = mesh(new THREE.TorusGeometry(0.353, 0.028, 12, 48), index % 2 === 0 ? palette.gold : palette.leatherDark, `SpineBand${index + 1}`)
    band.position.set(0, -0.07, z)
    book.add(band)
  })

  // Thin brass frame on the cover border, with gem-set corner diamonds.
  const trimGeometryX = new THREE.BoxGeometry(5.2, 0.028, 0.032)
  const trimGeometryZ = new THREE.BoxGeometry(0.032, 0.028, 3.52)
  ;[-1.735, 1.745].forEach((z, index) => {
    const trim = mesh(trimGeometryX, palette.gold, `CoverTrimX${index + 1}`)
    trim.position.set(0, -0.255, z)
    book.add(trim)
  })
  ;[-2.585, 2.585].forEach((x, index) => {
    const trim = mesh(trimGeometryZ, palette.gold, `CoverTrimZ${index + 1}`)
    trim.position.set(x, -0.255, 0.005)
    book.add(trim)
  })
  const cornerPositions = [
    [-2.6, -0.245, -1.78],
    [2.6, -0.245, -1.78],
    [-2.6, -0.245, 1.79],
    [2.6, -0.245, 1.79],
  ]
  cornerPositions.forEach(([x, y, z], index) => {
    const jewel = mesh(new THREE.OctahedronGeometry(0.105, 0), index % 2 === 0 ? palette.gold : palette.softGold, `CornerJewel${index + 1}`)
    jewel.scale.set(1, 0.55, 1)
    jewel.rotation.y = Math.PI / 4
    jewel.position.set(x, y, z)
    book.add(jewel)

    const setting = mesh(new THREE.TorusGeometry(0.14, 0.024, 10, 32), palette.gold, `CornerSetting${index + 1}`)
    setting.rotation.x = Math.PI / 2
    setting.position.set(x, y - 0.006, z)
    book.add(setting)
  })

  // Curved page sheets.
  const PAGE_SEG_U = 34
  const PAGE_SEG_V = 24
  function pageSurface(side, layer) {
    const xOuter = 2.48 - layer * 0.022
    const zMin = -1.8 + layer * 0.012
    const zMax = 1.58 - layer * 0.018
    const drop = layer * 0.036
    const depth = 0.32 + layer * 0.015
    const positions = []
    const uvs = []
    const indices = []

    for (let iv = 0; iv <= PAGE_SEG_V; iv += 1) {
      const v = iv / PAGE_SEG_V
      const z = THREE.MathUtils.lerp(zMin, zMax, v)
      for (let iu = 0; iu <= PAGE_SEG_U; iu += 1) {
        const u = iu / PAGE_SEG_U // 0 at the gutter, 1 at the fore-edge
        const x = side * (0.018 + xOuter * u)
        const lift = 0.44 * Math.pow(1 - u, 2.7)
        const arch = 0.13 * Math.sin(Math.PI * u) * Math.sin(Math.PI * (0.16 + 0.7 * v))
        const flutter = 0.028 * v * v * Math.sin(u * 7.4 + v * 2.2 + layer * 0.6)
        const foreEdge = 0.035 * Math.pow(u, 4)
        const y = 0.115 + lift + arch + flutter + foreEdge - depth * Math.pow(Math.abs(u - 0.13), 1.3) * 0.14 - drop
        positions.push(x, y, z)
        const worldLeft = side === 1 ? 0.018 : -(0.018 + xOuter)
        uvs.push((x - worldLeft) / xOuter, 1 - v)
      }
    }
    for (let iv = 0; iv < PAGE_SEG_V; iv += 1) {
      for (let iu = 0; iu < PAGE_SEG_U; iu += 1) {
        const a = iv * (PAGE_SEG_U + 1) + iu
        const b = a + 1
        const c = a + PAGE_SEG_U + 1
        const d = c + 1
        if (side === 1) indices.push(a, c, b, b, c, d)
        else indices.push(a, b, c, b, d, c)
      }
    }
    const geometry = new THREE.BufferGeometry()
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3))
    geometry.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2))
    geometry.setIndex(indices)
    geometry.computeVertexNormals()
    return geometry
  }

  for (const side of [-1, 1]) {
    for (let layer = 0; layer < 4; layer += 1) {
      const top = layer === 0
      const sideName = side === -1 ? 'Left' : 'Right'
      const page = mesh(
        pageSurface(side, layer),
        top ? palette.paperInk : palette.paper,
        top ? `Page${sideName}Ink` : `Page${sideName}Leaf${layer + 1}`,
      )
      page.renderOrder = top ? 2 : 1
      book.add(page)
    }
  }

  // Thin gilded leaf just below the top page, catching light at the fore-edge.
  for (const side of [-1, 1]) {
    const points = []
    for (let i = 0; i <= 28; i += 1) {
      const u = i / 28
      const x = side * (0.018 + 2.48 * u)
      const z = 1.57
      const y = 0.095 + 0.44 * Math.pow(1 - u, 2.7) + 0.028 * Math.sin(u * 7.4 + 2.2)
      points.push(new THREE.Vector3(x, y, z))
    }
    const curve = new THREE.CatmullRomCurve3(points)
    const edge = mesh(new THREE.TubeGeometry(curve, 48, 0.012, 6, false), palette.gold, side === -1 ? 'ForeEdgeGoldLeft' : 'ForeEdgeGoldRight')
    edge.position.z = 0.012
    book.add(edge)
  }

  // Silk ribbon bookmark falling over the front edge.
  {
    const curvePoints = [
      [0.17, 0.45, 0.75],
      [0.18, 0.47, 1.31],
      [0.12, 0.34, 1.74],
      [0.04, -0.03, 1.99],
      [-0.05, -0.53, 2.13],
      [-0.13, -0.86, 2.12],
      [-0.2, -1.03, 2.03],
    ]
    const positions = []
    const uvs = []
    const indices = []
    const halfWidth = 0.085
    curvePoints.forEach(([x, y, z], index) => {
      const t = index / (curvePoints.length - 1)
      const twist = Math.sin(t * Math.PI * 1.5) * 0.018
      positions.push(x - halfWidth, y + twist, z, x + halfWidth, y - twist, z)
      uvs.push(0, t, 1, t)
      if (index < curvePoints.length - 1) {
        const a = index * 2
        indices.push(a, a + 1, a + 2, a + 1, a + 3, a + 2)
      }
    })
    const geometry = new THREE.BufferGeometry()
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3))
    geometry.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2))
    geometry.setIndex(indices)
    geometry.computeVertexNormals()
    book.add(mesh(geometry, palette.silk, 'GarnetBookmark'))

    const tassel = mesh(new THREE.SphereGeometry(0.06, 16, 12), palette.gold, 'BookmarkBead')
    tassel.scale.set(1, 1.7, 1)
    tassel.position.set(-0.2, -1.08, 2.02)
    book.add(tassel)
  }

  /* ───────────────────────── Armillary astrolabe ───────────────────────── */
  const rig = new THREE.Group()
  rig.name = 'ArmillaryRig'
  rig.position.set(0, 0.05, 0)
  rig.rotation.set(0.22, -0.16, -0.06)
  scene.add(rig)

  const dial = new THREE.Group()
  dial.name = 'OrbitDial'
  rig.add(dial)

  const outerRing = mesh(new THREE.TorusGeometry(3.55, 0.045, 14, 220), palette.gold, 'OuterBrassRing')
  dial.add(outerRing)
  const outerFineRing = mesh(new THREE.TorusGeometry(3.42, 0.015, 10, 200), palette.softGold, 'OuterFineRing')
  dial.add(outerFineRing)

  // Tick marks, merged into one geometry to keep draw calls low.
  const tickParts = []
  for (let i = 0; i < 72; i += 1) {
    const angle = (i / 72) * TAU
    const major = i % 6 === 0
    const length = major ? 0.22 : 0.09
    const width = major ? 0.032 : 0.018
    const tick = new THREE.BoxGeometry(length, width, 0.03)
    tick.rotateZ(angle)
    const radius = major ? 3.23 : 3.27
    tick.translate(Math.cos(angle) * radius, Math.sin(angle) * radius, 0)
    tickParts.push(tick)
  }
  const tickMarks = mesh(mergeGeometries(tickParts, false), palette.softGold, 'DialTickMarks')
  dial.add(tickMarks)

  // Twelve tiny raised markers on the outermost ring.
  const markerParts = []
  for (let i = 0; i < 12; i += 1) {
    const angle = (i / 12) * TAU + Math.PI / 12
    const marker = new THREE.SphereGeometry(i % 3 === 0 ? 0.085 : 0.048, 12, 8)
    marker.translate(Math.cos(angle) * 3.55, Math.sin(angle) * 3.55, 0.02)
    markerParts.push(marker)
  }
  dial.add(mesh(mergeGeometries(markerParts, false), palette.softGold, 'DialMarkers'))

  // Cardinal star points: four elongated diamonds soldered to the ring.
  ;[0, Math.PI / 2, Math.PI, Math.PI * 1.5].forEach((angle, index) => {
    const star = mesh(new THREE.OctahedronGeometry(0.18, 0), index % 2 === 0 ? palette.softGold : palette.copper, `CardinalStar${index + 1}`)
    star.scale.set(0.52, 1.25, 0.5)
    star.position.set(Math.cos(angle) * 3.55, Math.sin(angle) * 3.55, 0.015)
    star.rotation.z = angle
    dial.add(star)
  })

  // Orbiter A: copper epicycle carrying a ruby satellite.
  const orbitA = new THREE.Group()
  orbitA.name = 'OrbiterA'
  orbitA.rotation.z = 0.55
  rig.add(orbitA)
  const ringA = mesh(new THREE.TorusGeometry(2.82, 0.028, 12, 200), palette.copper, 'CopperOrbitRing')
  orbitA.add(ringA)
  const arcA = mesh(new THREE.TorusGeometry(2.62, 0.018, 8, 180, Math.PI * 0.34), palette.softGold, 'CopperOrbitArc')
  arcA.rotation.z = 0.6
  orbitA.add(arcA)
  const rubyPos = new THREE.Vector3(Math.cos(-0.62) * 2.82, Math.sin(-0.62) * 2.82, 0)
  const ruby = mesh(new THREE.IcosahedronGeometry(0.2, 1), palette.ruby, 'RubySatellite')
  ruby.position.copy(rubyPos)
  orbitA.add(ruby)
  const rubyHalo = mesh(new THREE.TorusGeometry(0.3, 0.013, 8, 48), palette.softGold, 'RubySatelliteHalo')
  rubyHalo.position.copy(rubyPos)
  rubyHalo.rotation.set(1.02, 0.2, 0.2)
  orbitA.add(rubyHalo)

  // Orbiter B: fine gold circle with a luminous pearl moon and a small teal gem.
  const orbitB = new THREE.Group()
  orbitB.name = 'OrbiterB'
  orbitB.rotation.z = -0.72
  rig.add(orbitB)
  const ringB = mesh(new THREE.TorusGeometry(2.18, 0.025, 12, 180), palette.softGold, 'FineOrbitRing')
  orbitB.add(ringB)
  const pearlAngle = 2.38
  const moon = mesh(new THREE.SphereGeometry(0.205, 28, 20), palette.pearl, 'PearlMoon')
  moon.position.set(Math.cos(pearlAngle) * 2.18, Math.sin(pearlAngle) * 2.18, 0.02)
  orbitB.add(moon)
  const moonHalo = mesh(new THREE.TorusGeometry(0.31, 0.012, 8, 54), palette.gold, 'PearlMoonHalo')
  moonHalo.position.copy(moon.position)
  moonHalo.rotation.set(1.18, 0.4, 0.2)
  orbitB.add(moonHalo)
  const sapphireAngle = -0.35
  const sapphire = mesh(new THREE.OctahedronGeometry(0.105, 0), palette.sapphire, 'SapphireShard')
  sapphire.position.set(Math.cos(sapphireAngle) * 2.18, Math.sin(sapphireAngle) * 2.18, 0)
  sapphire.rotation.z = 0.4
  orbitB.add(sapphire)

  // Orbiter C: an inclined inner meridian through the book; it adds depth in 3D.
  const orbitC = new THREE.Group()
  orbitC.name = 'OrbiterC'
  orbitC.rotation.set(0.98, 0.22, 0.3)
  rig.add(orbitC)
  const ringC = mesh(new THREE.TorusGeometry(3.02, 0.021, 10, 200), palette.gold, 'InclinedMeridian')
  orbitC.add(ringC)
  const sun = mesh(new THREE.IcosahedronGeometry(0.115, 1), palette.moonlight, 'MeridianStar')
  sun.position.set(-2.14, -2.14, 0.01)
  orbitC.add(sun)

  /* ────────────────────────────── Star dust ────────────────────────────── */
  const dust = new THREE.Group()
  dust.name = 'StarDust'
  scene.add(dust)
  const dustMaterials = [palette.moonlight, palette.pearl, palette.ruby, palette.sapphire, palette.softGold]
  const seeded = (seed) => {
    const x = Math.sin(seed * 127.1 + 311.7) * 43758.5453
    return x - Math.floor(x)
  }
  for (let i = 0; i < 38; i += 1) {
    const s = i + 3
    const x = (seeded(s * 3.1) - 0.5) * 10.2
    const y = (seeded(s * 7.7) - 0.5) * 7.4
    const z = (seeded(s * 9.4) - 0.5) * 5.4 - 0.1
    if (Math.abs(x) < 1.9 && Math.abs(y) < 1.6 && z > -0.4) continue
    const radius = 0.025 + seeded(s * 13.7) * 0.045
    const star = mesh(new THREE.OctahedronGeometry(radius, 0), dustMaterials[i % dustMaterials.length], `DustStar${String(i + 1).padStart(2, '0')}`)
    star.position.set(x, y, z)
    star.rotation.set(seeded(s * 2.3) * TAU, seeded(s * 5.9) * TAU, seeded(s * 11.3) * TAU)
    const stretch = 1 + seeded(s * 4.7) * 2.3
    star.scale.set(0.78, stretch, 0.78)
    dust.add(star)
  }

  return scene
}

function latheBulb(points, materialRef, name) {
  const vectors = points.map(([radius, y]) => new THREE.Vector2(radius, y))
  return mesh(new THREE.LatheGeometry(vectors, 64), materialRef, name)
}

function buildCelestialHourglass() {
  const scene = new THREE.Scene()
  scene.name = 'CelestialHourglass'

  const rig = new THREE.Group()
  rig.name = 'HourglassRig'
  scene.add(rig)

  // Glass bulbs: two matching lathes that meet at the narrow neck.
  const bulbProfile = []
  const steps = 28
  for (let i = 0; i <= steps; i += 1) {
    const t = i / steps
    const r = 0.075 + 0.59 * Math.pow(Math.sin(t * Math.PI * 0.5), 1.35)
    bulbProfile.push([r, 0.08 + t * 1.4])
  }
  const topBulb = latheBulb(bulbProfile, palette.glass, 'UpperGlassBulb')
  topBulb.renderOrder = 3
  rig.add(topBulb)
  const bottomBulb = latheBulb(bulbProfile.map(([r, y]) => [r, -y]), palette.glass, 'LowerGlassBulb')
  bottomBulb.renderOrder = 3
  rig.add(bottomBulb)

  // Lacquered turned caps with brass rims.
  for (const [y, name] of [[1.62, 'Upper'], [-1.62, 'Lower']]) {
    const cap = mesh(new THREE.CylinderGeometry(0.7, 0.76, 0.18, 56), palette.lacquer, `${name}LacquerCap`)
    cap.position.y = y
    rig.add(cap)
    const rim = mesh(new THREE.TorusGeometry(0.735, 0.04, 12, 80), palette.gold, `${name}BrassRim`)
    rim.rotation.x = Math.PI / 2
    rim.position.y = y + (y > 0 ? -0.075 : 0.075)
    rig.add(rim)
    const upperRim = mesh(new THREE.TorusGeometry(0.68, 0.022, 10, 72), palette.softGold, `${name}FineRim`)
    upperRim.rotation.x = Math.PI / 2
    upperRim.position.y = y + (y > 0 ? 0.085 : -0.085)
    rig.add(upperRim)
  }
  const crown = mesh(new THREE.CylinderGeometry(0.2, 0.31, 0.16, 32), palette.gold, 'CrownFinialBase')
  crown.position.y = 1.79
  rig.add(crown)
  const orb = mesh(new THREE.SphereGeometry(0.135, 28, 18), palette.softGold, 'CrownOrb')
  orb.position.y = 1.94
  rig.add(orb)
  const finial = mesh(new THREE.ConeGeometry(0.115, 0.32, 24), palette.gold, 'LowerFinial')
  finial.rotation.z = Math.PI
  finial.position.y = -1.87
  rig.add(finial)

  // Three slender brass pillars frame the glass.
  for (let i = 0; i < 3; i += 1) {
    const angle = Math.PI / 6 + (i * TAU) / 3
    const pillar = mesh(new THREE.CylinderGeometry(0.034, 0.043, 3.18, 14), palette.gold, `BrassPillar${i + 1}`)
    pillar.position.set(Math.cos(angle) * 0.66, 0, Math.sin(angle) * 0.66)
    rig.add(pillar)
    for (const y of [-1.47, 1.47]) {
      const knob = mesh(new THREE.SphereGeometry(0.066, 18, 12), i === 1 ? palette.copper : palette.softGold, `PillarKnob${i + 1}${y > 0 ? 'Top' : 'Bottom'}`)
      knob.position.set(Math.cos(angle) * 0.66, y, Math.sin(angle) * 0.66)
      rig.add(knob)
    }
  }

  // Warm glowing sand inside the glass.
  const bottomPile = mesh(new THREE.ConeGeometry(0.42, 0.46, 40), palette.ember, 'LowerSandPile')
  bottomPile.position.y = -1.24
  rig.add(bottomPile)
  const topReservoir = mesh(new THREE.ConeGeometry(0.455, 0.54, 40), palette.ember, 'UpperSandReservoir')
  topReservoir.rotation.x = Math.PI
  topReservoir.position.y = 0.58
  rig.add(topReservoir)
  const neckBead = mesh(new THREE.CylinderGeometry(0.092, 0.092, 0.035, 28), palette.gold, 'NeckCollar')
  neckBead.position.y = 0
  rig.add(neckBead)
  const stream = mesh(new THREE.CylinderGeometry(0.014, 0.02, 0.84, 12), palette.ember, 'GlowingSandStream')
  stream.position.y = -0.55
  rig.add(stream)

  // A suspended ring of tiny embers; animated down the stream at runtime.
  const motes = new THREE.Group()
  motes.name = 'SandMotes'
  rig.add(motes)
  for (let i = 0; i < 16; i += 1) {
    const angle = (i / 16) * TAU
    const radius = 0.15 + (i % 4) * 0.07
    const mote = mesh(new THREE.SphereGeometry(0.016 + (i % 3) * 0.004, 8, 6), palette.ember, `Mote${String(i + 1).padStart(2, '0')}`)
    mote.position.set(Math.cos(angle) * radius, 0.84 - (i % 7) * 0.25, Math.sin(angle) * radius)
    motes.add(mote)
  }

  // Two crossed orbital rings turn at different speeds.
  const orbitA = new THREE.Group()
  orbitA.name = 'HourglassOrbitA'
  orbitA.rotation.set(1.12, 0, 0.4)
  scene.add(orbitA)
  const hoopA = mesh(new THREE.TorusGeometry(2.18, 0.03, 12, 190), palette.gold, 'HourglassHoopA')
  orbitA.add(hoopA)
  const starA = mesh(new THREE.IcosahedronGeometry(0.13, 1), palette.moonlight, 'HourglassStarA')
  starA.position.set(1.54, 1.54, 0)
  orbitA.add(starA)
  const arcA = mesh(new THREE.TorusGeometry(2.02, 0.022, 10, 170, Math.PI * 0.57), palette.copper, 'HourglassHoopArcA')
  arcA.rotation.z = -0.8
  arcA.position.z = 0.01
  orbitA.add(arcA)

  const orbitB = new THREE.Group()
  orbitB.name = 'HourglassOrbitB'
  orbitB.rotation.set(-0.76, 0.36, 0.9)
  scene.add(orbitB)
  const hoopB = mesh(new THREE.TorusGeometry(2.38, 0.026, 12, 200), palette.softGold, 'HourglassHoopB')
  orbitB.add(hoopB)
  const pearlPos = new THREE.Vector3(Math.cos(2.42) * 2.38, Math.sin(2.42) * 2.38, 0)
  const moon = mesh(new THREE.SphereGeometry(0.145, 26, 18), palette.pearl, 'HourglassMoon')
  moon.position.copy(pearlPos)
  orbitB.add(moon)
  const halo = mesh(new THREE.TorusGeometry(0.22, 0.01, 8, 48), palette.gold, 'HourglassMoonHalo')
  halo.position.copy(pearlPos)
  halo.rotation.set(0.95, 0.35, 0.2)
  orbitB.add(halo)

  // Floating sparks around the hourglass.
  const sparks = new THREE.Group()
  sparks.name = 'HourglassSparks'
  scene.add(sparks)
  const sparkMats = [palette.moonlight, palette.pearl, palette.ruby, palette.softGold]
  const seeded = (seed) => {
    const x = Math.sin(seed * 91.7 + 13.3) * 43758.5453
    return x - Math.floor(x)
  }
  for (let i = 0; i < 24; i += 1) {
    const s = i + 17
    const angle = seeded(s * 4.1) * TAU
    const radius = 1.35 + seeded(s * 6.3) * 1.7
    const spark = mesh(new THREE.OctahedronGeometry(0.022 + seeded(s * 7.9) * 0.035, 0), sparkMats[i % sparkMats.length], `Spark${String(i + 1).padStart(2, '0')}`)
    spark.position.set(Math.cos(angle) * radius, (seeded(s * 2.9) - 0.5) * 4.2, Math.sin(angle) * radius * 0.7)
    spark.scale.set(0.72, 1.6 + seeded(s * 5.3), 0.72)
    spark.rotation.set(0, seeded(s * 3.7) * TAU, 0.25)
    sparks.add(spark)
  }

  return scene
}

function buildPatronSeal() {
  const scene = new THREE.Scene()
  scene.name = 'PatronSeal'

  const seal = new THREE.Group()
  seal.name = 'SealRig'
  seal.rotation.x = 0.16
  scene.add(seal)

  // Medallion: a deep lacquer disk in a stepped brass bezel.
  const disk = mesh(new THREE.CylinderGeometry(1.64, 1.64, 0.16, 96), palette.lacquer, 'SealLacquerDisk')
  disk.rotation.x = Math.PI / 2
  seal.add(disk)
  for (const [radius, tube, mat, name, z] of [
    [1.68, 0.085, palette.gold, 'SealOuterBezel', 0.03],
    [1.48, 0.024, palette.softGold, 'SealInnerBezel', 0.085],
    [1.23, 0.014, palette.copper, 'SealFineGroove', 0.088],
  ]) {
    const ring = mesh(new THREE.TorusGeometry(radius, tube, 14, 140), mat, name)
    ring.position.z = z
    seal.add(ring)
  }

  // Engraved ticks on the lacquer.
  const ticks = []
  for (let i = 0; i < 36; i += 1) {
    const angle = (i / 36) * TAU
    const major = i % 3 === 0
    const tick = new THREE.BoxGeometry(major ? 0.2 : 0.09, major ? 0.028 : 0.017, 0.015)
    tick.rotateZ(angle)
    tick.translate(Math.cos(angle) * 1.36, Math.sin(angle) * 1.36, 0.095)
    ticks.push(tick)
  }
  seal.add(mesh(mergeGeometries(ticks, false), palette.softGold, 'SealEngravedTicks'))

  // Eight-point compass rose from two merged four-point stars.
  const starParts = []
  for (let i = 0; i < 8; i += 1) {
    const angle = (i / 8) * TAU
    const long = i % 2 === 0
    const geometry = new THREE.ConeGeometry(long ? 0.155 : 0.1, long ? 0.96 : 0.68, 4)
    geometry.rotateX(Math.PI / 2)
    geometry.rotateZ(angle)
    geometry.translate(Math.cos(angle) * (long ? 0.56 : 0.48), Math.sin(angle) * (long ? 0.56 : 0.48), 0.1)
    starParts.push(geometry)
  }
  const rose = mesh(mergeGeometries(starParts, false), palette.gold, 'SealCompassRose')
  seal.add(rose)
  const roseThin = mesh(new THREE.OctahedronGeometry(0.19, 0), palette.softGold, 'SealCenterDiamond')
  roseThin.scale.set(1.4, 1.4, 0.62)
  roseThin.position.z = 0.14
  seal.add(roseThin)
  const heart = mesh(new THREE.SphereGeometry(0.11, 24, 16), palette.sapphire, 'SealSapphireHeart')
  heart.scale.set(1, 1, 0.52)
  heart.position.z = 0.23
  seal.add(heart)

  // Tiny stars set at the four diagonal points.
  ;[0, 1, 2, 3].forEach((i) => {
    const angle = Math.PI / 4 + i * Math.PI / 2
    const jewel = mesh(new THREE.OctahedronGeometry(0.085, 0), i % 2 === 0 ? palette.pearl : palette.ruby, `SealJewel${i + 1}`)
    jewel.scale.set(0.8, 1.5, 0.45)
    jewel.position.set(Math.cos(angle) * 1.36, Math.sin(angle) * 1.36, 0.105)
    jewel.rotation.z = angle - Math.PI / 2
    seal.add(jewel)
  })

  // Outer satellite rings, in two oblique planes.
  const halo = new THREE.Group()
  halo.name = 'SealHalo'
  seal.add(halo)
  const haloA = mesh(new THREE.TorusGeometry(2.08, 0.028, 12, 180, Math.PI * 1.36), palette.gold, 'SealHaloArcA')
  haloA.rotation.z = 0.35
  halo.add(haloA)
  const haloB = mesh(new THREE.TorusGeometry(2.32, 0.02, 10, 190, Math.PI * 0.88), palette.copper, 'SealHaloArcB')
  haloB.rotation.set(0.22, -0.22, 2.7)
  halo.add(haloB)
  const orbs = new THREE.Group()
  orbs.name = 'SealOrbs'
  seal.add(orbs)
  for (let i = 0; i < 4; i += 1) {
    const angle = i * Math.PI / 2 + 0.6
    const jewel = mesh(new THREE.IcosahedronGeometry(i % 2 === 0 ? 0.09 : 0.06, 1), i % 2 === 0 ? palette.pearl : palette.moonlight, `SealOrb${i + 1}`)
    jewel.position.set(Math.cos(angle) * 2.08, Math.sin(angle) * 2.08, Math.sin(angle * 2) * 0.2)
    orbs.add(jewel)
  }

  return scene
}

async function exportScene(scene, filename) {
  const exporter = new GLTFExporter()
  const arrayBuffer = await exporter.parseAsync(scene, { binary: true, onlyVisible: true })
  const outputDirectory = path.resolve(process.cwd(), 'public/models')
  await mkdir(outputDirectory, { recursive: true })
  const target = path.join(outputDirectory, filename)
  await writeFile(target, Buffer.from(arrayBuffer))
  console.log(`${filename.padEnd(26)} ${(arrayBuffer.byteLength / 1024).toFixed(1).padStart(7)} KB`)
}

const scriptDirectory = path.dirname(fileURLToPath(import.meta.url))
process.chdir(path.resolve(scriptDirectory, '..'))

await exportScene(buildAstralCodex(), 'astral-codex.glb')
await exportScene(buildCelestialHourglass(), 'celestial-hourglass.glb')
await exportScene(buildPatronSeal(), 'astral-seal.glb')
