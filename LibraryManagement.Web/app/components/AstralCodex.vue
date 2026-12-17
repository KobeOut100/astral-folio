<script setup lang="ts">
import { Motion } from 'motion-v'
import * as THREE from 'three'
import { createThreeStage } from '~/utils/threeStage'
import type { ThreeStageController, ThreeStageFrame } from '~/utils/threeStage'

const mount = ref<HTMLElement | null>(null)
const loading = ref(true)
const failed = ref(false)
let controller: ThreeStageController | null = null
let unmounted = false

interface DustStar {
  object: THREE.Object3D
  scaleY: number
  phase: number
  speed: number
}

function drawPageTexture(side: 'left' | 'right'): HTMLCanvasElement {
  const canvas = document.createElement('canvas')
  canvas.width = 1024
  canvas.height = 1408
  const ctx = canvas.getContext('2d')
  if (!ctx) return canvas

  // Warm vellum with a gentle vignette.
  const paper = ctx.createLinearGradient(0, 0, canvas.width, canvas.height)
  paper.addColorStop(0, '#f8efd9')
  paper.addColorStop(0.5, '#f2e4c5')
  paper.addColorStop(1, '#e8d4ae')
  ctx.fillStyle = paper
  ctx.fillRect(0, 0, canvas.width, canvas.height)
  const vignette = ctx.createRadialGradient(512, 650, 220, 512, 700, 860)
  vignette.addColorStop(0, 'rgba(255,250,235,0)')
  vignette.addColorStop(0.7, 'rgba(117,77,36,0.03)')
  vignette.addColorStop(1, 'rgba(82,48,20,0.16)')
  ctx.fillStyle = vignette
  ctx.fillRect(0, 0, canvas.width, canvas.height)

  // Tiny deterministic fibres / foxing specks.
  for (let i = 0; i < 160; i += 1) {
    const x = (Math.sin(i * 71.3) * 43758.5 % 1 + 1) % 1 * canvas.width
    const y = (Math.sin(i * 31.7 + 9.2) * 43758.5 % 1 + 1) % 1 * canvas.height
    ctx.fillStyle = `rgba(108,74,35,${0.025 + (i % 5) * 0.008})`
    ctx.fillRect(x, y, 1 + (i % 3), 1)
  }

  const ink = '#273344'
  const sepia = '#6b5035'
  const gilt = '#a8762f'
  const garnet = '#8d3143'
  const centerRule = side === 'left' ? canvas.width - 58 : 58

  // Ruled border and corner fleurons.
  ctx.strokeStyle = 'rgba(151, 110, 54, 0.55)'
  ctx.lineWidth = 2
  ctx.strokeRect(66, 66, canvas.width - 132, canvas.height - 132)
  ctx.lineWidth = 1
  ctx.strokeRect(78, 78, canvas.width - 156, canvas.height - 156)
  ctx.fillStyle = gilt
  const cornerFleurons = [
    [78, 78],
    [canvas.width - 78, 78],
    [78, canvas.height - 78],
    [canvas.width - 78, canvas.height - 78],
  ] as const
  for (const [x, y] of cornerFleurons) {
    ctx.save()
    ctx.translate(x, y)
    ctx.rotate(Math.PI / 4)
    ctx.fillRect(-7, -7, 14, 14)
    ctx.restore()
  }
  ctx.strokeStyle = 'rgba(151, 110, 54, 0.28)'
  ctx.beginPath()
  ctx.moveTo(104, centerRule)
  ctx.lineTo(canvas.width - 104, centerRule)
  ctx.stroke()

  if (side === 'left') {
    // ── Left page: illuminated chapter opening.
    ctx.textAlign = 'center'
    ctx.fillStyle = sepia
    ctx.font = '600 25px "Manrope Variable", "Manrope", sans-serif'
    ctx.letterSpacing = '7px'
    ctx.fillText('ASTRAL FOLIO', canvas.width / 2, 148)
    ctx.font = 'italic 27px "Cormorant Garamond Variable", Georgia, serif'
    ctx.fillStyle = 'rgba(107,80,53,0.85)'
    ctx.letterSpacing = '1px'
    ctx.fillText('Liber primus · de libris et astris', canvas.width / 2, 190)

    ctx.fillStyle = ink
    ctx.font = '700 118px "Noto Serif SC Variable", "Noto Serif SC", serif'
    ctx.letterSpacing = '8px'
    ctx.fillText('星卷图志', canvas.width / 2, 358)
    ctx.fillStyle = garnet
    ctx.font = 'italic 600 48px "Cormorant Garamond Variable", Georgia, serif'
    ctx.letterSpacing = '2px'
    ctx.fillText('The Astral Atlas', canvas.width / 2, 438)

    // Ornamental divider.
    ctx.strokeStyle = gilt
    ctx.lineWidth = 2
    ctx.beginPath()
    ctx.moveTo(235, 484)
    ctx.lineTo(452, 484)
    ctx.moveTo(572, 484)
    ctx.lineTo(789, 484)
    ctx.stroke()
    ctx.fillStyle = gilt
    ctx.save()
    ctx.translate(512, 484)
    ctx.rotate(Math.PI / 4)
    ctx.fillRect(-10, -10, 20, 20)
    ctx.restore()
    for (const x of [480, 544]) {
      ctx.beginPath()
      ctx.arc(x, 484, 3.5, 0, Math.PI * 2)
      ctx.fill()
    }

    // Illuminated drop cap in a gilded square.
    const capX = 112
    const capY = 548
    ctx.fillStyle = 'rgba(168,118,47,0.12)'
    ctx.fillRect(capX, capY, 154, 164)
    ctx.strokeStyle = gilt
    ctx.lineWidth = 2
    ctx.strokeRect(capX + 8, capY + 8, 138, 148)
    ctx.fillStyle = garnet
    ctx.font = '600 138px "Cormorant Garamond Variable", Georgia, serif'
    ctx.textAlign = 'center'
    ctx.fillText('S', capX + 77, capY + 130)

    ctx.textAlign = 'left'
    ctx.fillStyle = ink
    ctx.font = '500 38px "Cormorant Garamond Variable", Georgia, serif'
    ctx.letterSpacing = '0.2px'
    const opening = [
      'tars are patient readers.',
      'They lean toward every open',
      'book, listening for the',
      'quiet turn of a page.',
    ]
    opening.forEach((line, index) => ctx.fillText(line, 294, 590 + index * 48))

    const bodyLines = [
      '每本书，都是一座微小的天文台。',
      '掀开封面，屋顶便悄然隐去；',
      '蓄谋已久的星光俯身而来，',
      '陌生的思想，成了照亮自己的灯。',
      '',
      '当夜色漫过书脊，我们循着',
      '铅字之间的微光，辨认世界',
      '辽阔而温柔的轮廓。',
    ]
    ctx.font = '500 38px "Noto Serif SC Variable", "Noto Serif SC", serif'
    ctx.fillStyle = 'rgba(39,51,68,0.92)'
    bodyLines.forEach((line, index) => {
      ctx.fillText(line, 112, 790 + index * 58)
    })

    // Celestial ornament at the foot of the page.
    ctx.save()
    ctx.translate(512, 1224)
    ctx.strokeStyle = gilt
    ctx.lineWidth = 1.5
    for (const radius of [52, 74, 92]) {
      ctx.beginPath()
      ctx.arc(0, 0, radius, 0, Math.PI * 2)
      ctx.stroke()
    }
    ctx.fillStyle = 'rgba(168,118,47,0.9)'
    for (let i = 0; i < 12; i += 1) {
      const angle = (i / 12) * Math.PI * 2
      ctx.beginPath()
      ctx.arc(Math.cos(angle) * 74, Math.sin(angle) * 74, i % 3 === 0 ? 5 : 3, 0, Math.PI * 2)
      ctx.fill()
    }
    ctx.rotate(Math.PI / 4)
    ctx.fillRect(-8, -8, 16, 16)
    ctx.restore()
    ctx.textAlign = 'right'
    ctx.font = 'italic 28px "Cormorant Garamond Variable", Georgia, serif'
    ctx.fillStyle = sepia
    ctx.letterSpacing = '1px'
    ctx.fillText('— 07 —', canvas.width - 112, 1292)
  } else {
    // ── Right page: hand-engraved planisphere.
    ctx.textAlign = 'center'
    ctx.fillStyle = sepia
    ctx.font = '600 25px "Manrope Variable", "Manrope", sans-serif'
    ctx.letterSpacing = '7px'
    ctx.fillText('TABVLA STELLARVM', canvas.width / 2, 148)
    ctx.font = 'italic 29px "Cormorant Garamond Variable", Georgia, serif'
    ctx.fillStyle = 'rgba(107,80,53,0.85)'
    ctx.letterSpacing = '1px'
    ctx.fillText('A planisphere for the wandering reader', canvas.width / 2, 192)

    const cx = 512
    const cy = 690
    // Outer degree rings.
    for (const [radius, width, alpha] of [[414, 2.4, 0.8], [398, 1, 0.5], [318, 1.6, 0.72], [238, 1.2, 0.62], [146, 1, 0.46]] as const) {
      ctx.beginPath()
      ctx.arc(cx, cy, radius, 0, Math.PI * 2)
      ctx.strokeStyle = `rgba(139, 49, 67, ${alpha * 0.55})`
      ctx.lineWidth = width
      ctx.stroke()
    }
    // Degree ticks.
    for (let i = 0; i < 120; i += 1) {
      const angle = (i / 120) * Math.PI * 2 - Math.PI / 2
      const long = i % 10 === 0
      ctx.strokeStyle = long ? 'rgba(139,49,67,0.7)' : 'rgba(107,80,53,0.35)'
      ctx.lineWidth = long ? 2 : 1
      ctx.beginPath()
      ctx.moveTo(cx + Math.cos(angle) * (long ? 372 : 384), cy + Math.sin(angle) * (long ? 372 : 384))
      ctx.lineTo(cx + Math.cos(angle) * 396, cy + Math.sin(angle) * 396)
      ctx.stroke()
    }

    // Eccentric ecliptic and compass axes.
    ctx.save()
    ctx.translate(cx, cy)
    ctx.rotate(-0.36)
    ctx.strokeStyle = 'rgba(39,51,68,0.48)'
    ctx.lineWidth = 1.4
    ctx.beginPath()
    ctx.ellipse(0, 0, 312, 212, 0, 0, Math.PI * 2)
    ctx.stroke()
    ctx.setLineDash([5, 9])
    ctx.beginPath()
    ctx.ellipse(10, 0, 242, 174, 0, 0, Math.PI * 2)
    ctx.stroke()
    ctx.setLineDash([])
    ctx.restore()

    // Compass rose lines at the centre.
    ctx.strokeStyle = 'rgba(168,118,47,0.68)'
    ctx.lineWidth = 1.2
    for (let i = 0; i < 16; i += 1) {
      const angle = (i / 16) * Math.PI * 2
      const radius = i % 4 === 0 ? 238 : i % 2 === 0 ? 164 : 92
      ctx.beginPath()
      ctx.moveTo(cx, cy)
      ctx.lineTo(cx + Math.cos(angle) * radius, cy + Math.sin(angle) * radius)
      ctx.stroke()
    }
    ctx.fillStyle = 'rgba(168,118,47,0.15)'
    ctx.beginPath()
    ctx.arc(cx, cy, 144, 0, Math.PI * 2)
    ctx.fill()

    // Constellations: [x, y, magnitude].
    const constellations: Array<Array<[number, number, number]>> = [
      [[-192, -230, 6], [-126, -270, 4], [-66, -216, 5], [-88, -142, 4], [-20, -102, 6], [30, -168, 4], [100, -146, 5]],
      [[156, 52, 6], [218, 12, 4], [278, 58, 6], [250, 122, 4], [178, 142, 5]],
      [[-244, 54, 4], [-186, 110, 6], [-112, 86, 4], [-148, 160, 4], [-218, 188, 5]],
      [[-26, 264, 4], [46, 220, 6], [96, 280, 4], [68, 340, 5]],
    ]
    for (const group of constellations) {
      ctx.strokeStyle = 'rgba(49,62,86,0.5)'
      ctx.lineWidth = 1.4
      ctx.beginPath()
      group.forEach(([dx, dy], index) => {
        if (index === 0) ctx.moveTo(cx + dx, cy + dy)
        else ctx.lineTo(cx + dx, cy + dy)
      })
      ctx.stroke()
      group.forEach(([dx, dy, size], index) => {
        ctx.fillStyle = index % 3 === 0 ? garnet : '#3b4258'
        starShape(ctx, cx + dx, cy + dy, size, 0.25)
      })
    }

    // Tiny field stars as gilded dots.
    for (let i = 0; i < 48; i += 1) {
      const angle = i * 2.399963
      const radius = 26 + Math.sqrt(i) * 52
      if (radius > 370) continue
      const sx = cx + Math.cos(angle) * radius
      const sy = cy + Math.sin(angle) * radius * 0.96
      ctx.fillStyle = i % 5 === 0 ? 'rgba(141,49,67,0.75)' : 'rgba(80,66,50,0.55)'
      ctx.beginPath()
      ctx.arc(sx, sy, 1.4 + (i % 3), 0, Math.PI * 2)
      ctx.fill()
    }

    // Centre sun.
    const sunGradient = ctx.createRadialGradient(cx - 8, cy - 8, 4, cx, cy, 54)
    sunGradient.addColorStop(0, '#f9e7b7')
    sunGradient.addColorStop(0.45, '#d8a14e')
    sunGradient.addColorStop(1, '#9a6328')
    ctx.fillStyle = sunGradient
    ctx.beginPath()
    ctx.arc(cx, cy, 44, 0, Math.PI * 2)
    ctx.fill()
    ctx.strokeStyle = 'rgba(92,54,25,0.65)'
    ctx.lineWidth = 2
    for (let i = 0; i < 16; i += 1) {
      const angle = (i / 16) * Math.PI * 2
      const inner = 52
      const outer = i % 2 === 0 ? 76 : 64
      ctx.beginPath()
      ctx.moveTo(cx + Math.cos(angle) * inner, cy + Math.sin(angle) * inner)
      ctx.lineTo(cx + Math.cos(angle) * outer, cy + Math.sin(angle) * outer)
      ctx.stroke()
    }
    // A small crescent in the sun's heart.
    ctx.fillStyle = '#f6e9c9'
    ctx.beginPath()
    ctx.arc(cx, cy, 20, 0, Math.PI * 2)
    ctx.fill()
    ctx.fillStyle = '#c98e3e'
    ctx.beginPath()
    ctx.arc(cx + 8, cy - 3, 18, 0, Math.PI * 2)
    ctx.fill()

    // Cardinal zodiac medallions around the dial.
    const glyphs = ['I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI', 'XII']
    for (let i = 0; i < 12; i += 1) {
      const angle = (i / 12) * Math.PI * 2 - Math.PI / 2
      const gx = cx + Math.cos(angle) * 358
      const gy = cy + Math.sin(angle) * 358
      ctx.save()
      ctx.translate(gx, gy)
      ctx.fillStyle = '#f2e3c4'
      ctx.beginPath()
      ctx.arc(0, 0, 25, 0, Math.PI * 2)
      ctx.fill()
      ctx.strokeStyle = 'rgba(141,49,67,0.65)'
      ctx.lineWidth = 1.6
      ctx.stroke()
      ctx.fillStyle = i % 3 === 0 ? garnet : ink
      ctx.font = '600 21px "Cormorant Garamond Variable", Georgia, serif'
      ctx.textAlign = 'center'
      ctx.textBaseline = 'middle'
      ctx.fillText(glyphs[i] ?? '', 0, 1)
      ctx.restore()
    }

    ctx.textBaseline = 'alphabetic'
    ctx.textAlign = 'center'
    ctx.fillStyle = sepia
    ctx.font = 'italic 31px "Cormorant Garamond Variable", Georgia, serif'
    ctx.letterSpacing = '1.2px'
    ctx.fillText('Per aspera ad astra — through pages, to the stars', canvas.width / 2, 1224)
    ctx.strokeStyle = 'rgba(151,110,54,0.5)'
    ctx.lineWidth = 1.5
    ctx.beginPath()
    ctx.moveTo(286, 1262)
    ctx.lineTo(442, 1262)
    ctx.moveTo(582, 1262)
    ctx.lineTo(738, 1262)
    ctx.stroke()
    ctx.fillStyle = gilt
    ctx.save()
    ctx.translate(512, 1262)
    ctx.rotate(Math.PI / 4)
    ctx.fillRect(-7, -7, 14, 14)
    ctx.restore()
  }

  return canvas
}

function starShape(ctx: CanvasRenderingContext2D, x: number, y: number, size: number, alpha: number) {
  ctx.save()
  ctx.translate(x, y)
  ctx.fillStyle = `rgba(168, 118, 47, ${0.55 + alpha})`
  ctx.beginPath()
  for (let i = 0; i < 8; i += 1) {
    const angle = (i / 8) * Math.PI * 2 - Math.PI / 2
    const radius = i % 2 === 0 ? size * 1.6 : size * 0.45
    const px = Math.cos(angle) * radius
    const py = Math.sin(angle) * radius
    if (i === 0) ctx.moveTo(px, py)
    else ctx.lineTo(px, py)
  }
  ctx.closePath()
  ctx.fill()
  ctx.restore()
}

onMounted(() => {
  const host = mount.value
  if (!host) return
  let dustStars: DustStar[] = []
  let nightDust: THREE.Points | null = null
  let nightDustMaterial: THREE.PointsMaterial | null = null
  let pageTextures: THREE.CanvasTexture[] = []
  let glowMaterials: THREE.MeshStandardMaterial[] = []
  let rubyHalo: THREE.Object3D | null = null
  let moonHalo: THREE.Object3D | null = null
  let haloRubyBaseZ = 0.2
  let haloMoonBaseZ = 0.2
  let originalPageMaterial: THREE.Material | null = null

  const paintPages = () => {
    const right = drawPageTexture('right')
    const left = drawPageTexture('left')
    const sources = [left, right]
    const names = ['PageLeftInk', 'PageRightInk']
    if (pageTextures.length === 0) {
      const renderer = controllerRenderer
      const anisotropy = renderer ? Math.min(8, renderer.capabilities.getMaxAnisotropy()) : 1
      pageTextures = sources.map((source) => {
        const texture = new THREE.CanvasTexture(source)
        texture.colorSpace = THREE.SRGBColorSpace
        texture.anisotropy = anisotropy
        texture.needsUpdate = true
        return texture
      })
      return
    }
    sources.forEach((source, index) => {
      const texture = pageTextures[index]
      if (!texture) return
      const ctx = source.getContext('2d')
      if (!ctx) return
      texture.image = source
      texture.needsUpdate = true
      void ctx
    })
  }

  let controllerRenderer: THREE.WebGLRenderer | null = null
  controller = createThreeStage(host, {
    modelUrl: '/models/astral-codex.glb',
    cameraFov: 32,
    cameraDistance: 13.4,
    fitWidth: 7.65,
    fitHeight: 7.8,
    target: [0, 0.08, 0],
    exposure: 1.18,
    reducedMotion: window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    onModel(frame) {
      controllerRenderer = frame.renderer
      paintPages()
      const rightTexture = pageTextures[1]
      const leftTexture = pageTextures[0]
      const inkMeshes: Array<[THREE.Mesh, THREE.CanvasTexture | undefined]> = []
      frame.model.traverse((object) => {
        const mesh = object as THREE.Mesh
        if (mesh.name === 'PageLeftInk') inkMeshes.push([mesh, leftTexture])
        if (mesh.name === 'PageRightInk') inkMeshes.push([mesh, rightTexture])
        if (mesh.name === 'PearlMoon') glowMaterials.push(mesh.material as THREE.MeshStandardMaterial)
        if (mesh.name === 'RubySatellite') glowMaterials.push(mesh.material as THREE.MeshStandardMaterial)
        if (mesh.name === 'RubySatelliteHalo') rubyHalo = mesh
        if (mesh.name === 'PearlMoonHalo') moonHalo = mesh
        if (mesh.name.startsWith('DustStar') && !mesh.name.includes('Halo')) {
          dustStars.push({
            object: mesh,
            scaleY: mesh.scale.y,
            phase: dustStars.length * 1.71,
            speed: 0.7 + (dustStars.length % 7) * 0.13,
          })
        }
        void mesh
      })
      for (const [mesh, texture] of inkMeshes) {
        originalPageMaterial = mesh.material as THREE.Material
        mesh.material = new THREE.MeshStandardMaterial({
          map: texture ?? null,
          roughness: 0.8,
          metalness: 0.02,
          side: THREE.DoubleSide,
          color: 0xffffff,
        })
      }
      originalPageMaterial?.dispose()
      if (rubyHalo) haloRubyBaseZ = rubyHalo.rotation.z
      if (moonHalo) haloMoonBaseZ = moonHalo.rotation.z
      glowMaterials = [...new Set(glowMaterials)]

      // Re-draw the pages once the web fonts are available so canvas lettering matches the page.
      if (document.fonts?.ready) {
        document.fonts.ready.then(() => {
          if (!unmounted) paintPages()
        }).catch(() => {})
      }

      // Soft additive dust glints layered around the armillary.
      const spriteCanvas = document.createElement('canvas')
      spriteCanvas.width = 64
      spriteCanvas.height = 64
      const sctx = spriteCanvas.getContext('2d')
      if (sctx) {
        const gradient = sctx.createRadialGradient(32, 32, 0, 32, 32, 32)
        gradient.addColorStop(0, 'rgba(255,248,223,1)')
        gradient.addColorStop(0.24, 'rgba(255,224,164,0.72)')
        gradient.addColorStop(0.6, 'rgba(255,200,120,0.16)')
        gradient.addColorStop(1, 'rgba(255,190,100,0)')
        sctx.fillStyle = gradient
        sctx.fillRect(0, 0, 64, 64)
      }
      const sprite = new THREE.CanvasTexture(spriteCanvas)
      sprite.colorSpace = THREE.SRGBColorSpace
      const positions: number[] = []
      const colors: number[] = []
      let seed = 19
      const rand = () => {
        seed = (seed * 9301 + 49297) % 233280
        return seed / 233280
      }
      for (let i = 0; i < 120; i += 1) {
        const angle = rand() * Math.PI * 2
        const radius = 1.1 + Math.pow(rand(), 0.62) * 3.7
        positions.push(Math.cos(angle) * radius, Math.sin(angle) * radius * 0.92, (rand() - 0.5) * 3.1)
        const tone = rand()
        if (tone > 0.68) colors.push(0.6, 0.95, 0.9)
        else if (tone > 0.28) colors.push(1, 0.84, 0.6)
        else colors.push(1, 0.65, 0.7)
      }
      const dustGeometry = new THREE.BufferGeometry()
      dustGeometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3))
      dustGeometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3))
      nightDustMaterial = new THREE.PointsMaterial({
        size: 0.135,
        map: sprite,
        vertexColors: true,
        transparent: true,
        opacity: 0.82,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
        sizeAttenuation: true,
      })
      nightDust = new THREE.Points(dustGeometry, nightDustMaterial)
      nightDust.name = 'RuntimeNightDust'
      frame.scene.add(nightDust)
    },
    onFrame(frame: ThreeStageFrame) {
      const t = frame.elapsed
      frame.model.position.y = Math.sin(t * 0.68) * 0.105
      frame.model.rotation.y = Math.sin(t * 0.23) * 0.055 + frame.pointerX * 0.17
      frame.model.rotation.x = Math.sin(t * 0.34) * 0.022 - frame.pointerY * 0.075

      const dial = frame.model.getObjectByName('OrbitDial')
      const orbitA = frame.model.getObjectByName('OrbiterA')
      const orbitB = frame.model.getObjectByName('OrbiterB')
      const orbitC = frame.model.getObjectByName('OrbiterC')
      const book = frame.model.getObjectByName('BookAssembly')
      if (dial) dial.rotation.z = -t * 0.034 + frame.pointerX * 0.035
      if (orbitA) orbitA.rotation.z = 0.55 + t * 0.115
      if (orbitB) orbitB.rotation.z = -0.72 - t * 0.165
      if (orbitC) orbitC.rotation.z = 0.3 + t * 0.055
      if (book) {
        book.rotation.x = 0.96 + Math.sin(t * 0.56) * 0.018 - frame.pointerY * 0.028
        book.position.y = 0.06 + Math.sin(t * 0.92 + 0.8) * 0.022
      }
      if (rubyHalo) rubyHalo.rotation.z = haloRubyBaseZ + t * 0.5
      if (moonHalo) moonHalo.rotation.z = haloMoonBaseZ - t * 0.36
      for (const star of dustStars) {
        const twinkle = 0.68 + 0.34 * Math.sin(t * star.speed * 1.8 + star.phase)
        star.object.scale.y = star.scaleY * twinkle
      }
      glowMaterials.forEach((material, index) => {
        const base = index === 0 ? 0.55 : 0.78
        material.emissiveIntensity = base + Math.sin(t * (1.2 + index * 0.35) + index) * 0.16
      })
      if (nightDust) {
        nightDust.rotation.z = t * 0.025
        nightDust.rotation.x = Math.sin(t * 0.17) * 0.08
      }
      if (nightDustMaterial) nightDustMaterial.opacity = 0.7 + Math.sin(t * 0.8) * 0.12
    },
  })

  controller.ready.then(() => {
    if (!unmounted) loading.value = false
  }).catch(() => {
    if (!unmounted) {
      loading.value = false
      failed.value = true
    }
  })
})

onBeforeUnmount(() => {
  unmounted = true
  controller?.dispose()
  controller = null
})
</script>

<template>
  <div class="codex-stage" :class="{ 'is-ready': !loading && !failed, 'is-failed': failed }" aria-hidden="true">
    <div class="codex-stage__aura" />
    <div class="codex-stage__halo-ring codex-stage__halo-ring--one" />
    <div class="codex-stage__halo-ring codex-stage__halo-ring--two" />
    <div ref="mount" class="codex-stage__mount" />

    <Motion
      v-if="!failed"
      class="codex-stage__annotation codex-stage__annotation--top"
      :initial="{ opacity: 0, y: 14 }"
      :animate="loading ? { opacity: 0, y: 14 } : { opacity: 1, y: 0 }"
      :transition="{ duration: 1.1, delay: 0.55, ease: [0.2, 0.8, 0.2, 1] }"
    >
      <span class="codex-stage__annotation-number">01</span>
      <span>
        <b>星卷仪</b>
        <small>THE ASTRAL CODEX</small>
      </span>
    </Motion>

    <Motion
      v-if="!failed"
      class="codex-stage__annotation codex-stage__annotation--bottom"
      :initial="{ opacity: 0 }"
      :animate="loading ? { opacity: 0 } : { opacity: 1 }"
      :transition="{ duration: 1.2, delay: 0.9 }"
    >
      <span class="codex-stage__cursor-dot" />
      移动光标 · 轻转星盘
    </Motion>

    <Transition name="stage-fade">
      <div v-if="loading" class="codex-stage__loading">
        <span class="codex-stage__spinner" />
        星轨校准中
      </div>
    </Transition>

    <div v-if="failed" class="codex-stage__fallback">
      <div class="codex-stage__fallback-orbit" />
      <span>✦</span>
      <b>星卷仪</b>
      <small>3D 场景暂不可用，请开启 WebGL 后重试。</small>
    </div>
  </div>
</template>
