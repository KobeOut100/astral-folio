import * as THREE from 'three'
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js'

export interface ThreeStageFrame {
  model: THREE.Group
  scene: THREE.Scene
  camera: THREE.PerspectiveCamera
  renderer: THREE.WebGLRenderer
  /** Smoothed, normalized pointer position (-1 … 1 on both axes). */
  pointerX: number
  pointerY: number
  /** Seconds since the stage started; frozen for reduced-motion visitors. */
  elapsed: number
  delta: number
  width: number
  height: number
  reducedMotion: boolean
}

export interface ThreeStageOptions {
  modelUrl: string
  cameraFov?: number
  cameraDistance?: number
  fitWidth?: number
  fitHeight?: number
  target?: [number, number, number]
  exposure?: number
  reducedMotion?: boolean
  onModel?: (frame: Omit<ThreeStageFrame, 'pointerX' | 'pointerY' | 'elapsed' | 'delta'>) => void
  onFrame?: (frame: ThreeStageFrame) => void
}

export interface ThreeStageController {
  ready: Promise<void>
  dispose: () => void
}

/**
 * Small, dependency-free Three.js stage: renders one GLB with filmic lighting,
 * pointer parallax, visibility-aware animation and strict GPU cleanup.
 */
export function createThreeStage(container: HTMLElement, options: ThreeStageOptions): ThreeStageController {
  let disposed = false
  let rafId = 0
  let inView = true
  let readyResolve!: () => void
  let readyReject!: (reason: unknown) => void
  const ready = new Promise<void>((resolve, reject) => {
    readyResolve = resolve
    readyReject = reject
  })

  const reducedMotion = options.reducedMotion ?? false
  const scene = new THREE.Scene()
  let renderer: THREE.WebGLRenderer
  try {
    renderer = new THREE.WebGLRenderer({
      alpha: true,
      antialias: true,
      powerPreference: 'high-performance',
      preserveDrawingBuffer: false,
    })
  } catch (error) {
    readyReject(error)
    return { ready, dispose: () => {} }
  }

  renderer.setClearColor(0x000000, 0)
  renderer.outputColorSpace = THREE.SRGBColorSpace
  renderer.toneMapping = THREE.ACESFilmicToneMapping
  renderer.toneMappingExposure = options.exposure ?? 1.16
  renderer.domElement.className = 'three-stage__canvas'
  renderer.domElement.setAttribute('aria-hidden', 'true')
  container.appendChild(renderer.domElement)

  const camera = new THREE.PerspectiveCamera(options.cameraFov ?? 32, 1, 0.1, 80)
  const target = new THREE.Vector3(...(options.target ?? [0, 0.05, 0]))

  // Gallery-style mixed lighting: warm key from the upper right, cool rim on the left.
  scene.add(new THREE.HemisphereLight(0xdce8ff, 0x0b1424, 1.2))
  const keyLight = new THREE.DirectionalLight(0xffe4b5, 3.1)
  keyLight.position.set(5, 6.5, 7)
  scene.add(keyLight)
  const rimLight = new THREE.DirectionalLight(0x6bc7ff, 2.2)
  rimLight.position.set(-6, 2.5, 4)
  scene.add(rimLight)
  const lowerFill = new THREE.PointLight(0x49e2d3, 30, 22, 1.8)
  lowerFill.position.set(4, -4.2, 4.2)
  scene.add(lowerFill)
  const warmKick = new THREE.PointLight(0xff9a56, 26, 18, 1.8)
  warmKick.position.set(-4.2, 0.4, 4.5)
  scene.add(warmKick)

  let width = 1
  let height = 1
  const baseDistance = options.cameraDistance ?? 13
  const fitWidth = options.fitWidth ?? 7.4
  const fitHeight = options.fitHeight ?? 7.4
  const tanHalfFov = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))

  function resize() {
    width = Math.max(container.clientWidth, 1)
    height = Math.max(container.clientHeight, 1)
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2))
    renderer.setSize(width, height, false)
    camera.aspect = width / height
    const distanceForWidth = (fitWidth / 2) / (tanHalfFov * camera.aspect)
    const distanceForHeight = (fitHeight / 2) / tanHalfFov
    camera.position.set(0, 0.15, Math.max(baseDistance, distanceForWidth, distanceForHeight))
    camera.lookAt(target)
    camera.updateProjectionMatrix()
    if (!rafId) renderOnce()
  }

  /* Pointer parallax */
  const pointerTarget = { x: 0, y: 0 }
  const pointer = { x: 0, y: 0 }
  function onPointerMove(event: PointerEvent) {
    if (event.pointerType === 'touch') return
    pointerTarget.x = (event.clientX / window.innerWidth - 0.5) * 2
    pointerTarget.y = (event.clientY / window.innerHeight - 0.5) * 2
  }
  function resetPointer() {
    pointerTarget.x = 0
    pointerTarget.y = 0
  }

  /* Model */
  let model: THREE.Group | null = null
  const loader = new GLTFLoader()
  loader.loadAsync(options.modelUrl).then((gltf) => {
    if (disposed) return
    model = gltf.scene
    scene.add(model)
    options.onModel?.({
      model,
      scene,
      camera,
      renderer,
      width,
      height,
      reducedMotion,
    })
    renderOnce()
    readyResolve()
    schedule()
  }).catch((error) => {
    if (!disposed) readyReject(error)
    console.error('[AstralFolio] Unable to load 3D model', options.modelUrl, error)
  })

  let elapsed = 0
  let lastTimestamp = 0
  let renderedOnce = false

  function renderOnce() {
    if (!model || disposed) return
    renderer.render(scene, camera)
    renderedOnce = true
  }

  function tick(timestamp: number) {
    rafId = 0
    if (disposed || !model || !inView || document.hidden) return
    if (!lastTimestamp) lastTimestamp = timestamp
    const delta = Math.min((timestamp - lastTimestamp) / 1000, 0.05)
    lastTimestamp = timestamp
    elapsed += delta
    const ease = 1 - Math.exp(-delta * 4.2)
    pointer.x += (pointerTarget.x - pointer.x) * ease
    pointer.y += (pointerTarget.y - pointer.y) * ease

    options.onFrame?.({
      model,
      scene,
      camera,
      renderer,
      pointerX: pointer.x,
      pointerY: pointer.y,
      elapsed,
      delta,
      width,
      height,
      reducedMotion,
    })
    renderer.render(scene, camera)
    schedule()
  }

  function schedule() {
    if (disposed || reducedMotion || rafId || !inView || document.hidden || !model) return
    rafId = window.requestAnimationFrame(tick)
  }

  function onVisibilityChange() {
    if (document.hidden) {
      if (rafId) window.cancelAnimationFrame(rafId)
      rafId = 0
      lastTimestamp = 0
    } else {
      schedule()
    }
  }

  const resizeObserver = new ResizeObserver(resize)
  resizeObserver.observe(container)
  const intersectionObserver = new IntersectionObserver((entries) => {
    inView = entries.some(entry => entry.isIntersecting)
    if (inView) schedule()
    else {
      if (rafId) window.cancelAnimationFrame(rafId)
      rafId = 0
      lastTimestamp = 0
    }
  }, { threshold: 0.02 })
  intersectionObserver.observe(container)

  window.addEventListener('pointermove', onPointerMove, { passive: true })
  window.addEventListener('blur', resetPointer)
  document.addEventListener('visibilitychange', onVisibilityChange)

  resize()

  return {
    ready,
    dispose() {
      if (disposed) return
      disposed = true
      if (rafId) window.cancelAnimationFrame(rafId)
      resizeObserver.disconnect()
      intersectionObserver.disconnect()
      window.removeEventListener('pointermove', onPointerMove)
      window.removeEventListener('blur', resetPointer)
      document.removeEventListener('visibilitychange', onVisibilityChange)
      if (model) {
        model.traverse((object) => {
          const meshLike = object as THREE.Mesh
          if (meshLike.geometry) meshLike.geometry.dispose()
          const materials = Array.isArray(meshLike.material) ? meshLike.material : meshLike.material ? [meshLike.material] : []
          for (const material of materials) {
            for (const value of Object.values(material)) {
              if (value instanceof THREE.Texture) value.dispose()
            }
            material.dispose()
          }
        })
      }
      renderer.dispose()
      renderer.forceContextLoss()
      renderer.domElement.remove()
      void renderedOnce
    },
  }
}
