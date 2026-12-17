<script setup lang="ts">
import * as THREE from 'three'
import { createThreeStage } from '~/utils/threeStage'
import type { ThreeStageController } from '~/utils/threeStage'

const mount = ref<HTMLElement | null>(null)
const loading = ref(true)
const failed = ref(false)
let controller: ThreeStageController | null = null
let unmounted = false

interface Mote {
  object: THREE.Object3D
  phase: number
  radius: number
  angle: number
}

interface Spark {
  object: THREE.Object3D
  baseY: number
  baseScaleY: number
  phase: number
}

onMounted(() => {
  const host = mount.value
  if (!host) return
  const motes: Mote[] = []
  const sparks: Spark[] = []
  let emberMaterial: THREE.MeshStandardMaterial | null = null
  let orbitABaseZ = 0.4
  let orbitBBaseZ = 0.9

  controller = createThreeStage(host, {
    modelUrl: '/models/celestial-hourglass.glb',
    cameraFov: 31,
    cameraDistance: 12.6,
    fitWidth: 6.2,
    fitHeight: 6.5,
    target: [0, 0, 0],
    exposure: 1.25,
    reducedMotion: window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    onModel(frame) {
      const orbitA = frame.model.getObjectByName('HourglassOrbitA')
      const orbitB = frame.model.getObjectByName('HourglassOrbitB')
      if (orbitA) orbitABaseZ = orbitA.rotation.z
      if (orbitB) orbitBBaseZ = orbitB.rotation.z
      const sandMotes = frame.model.getObjectByName('SandMotes')
      sandMotes?.children.forEach((child, index) => {
        motes.push({
          object: child,
          phase: index / 16,
          radius: Math.hypot(child.position.x, child.position.z),
          angle: Math.atan2(child.position.z, child.position.x),
        })
      })
      const sparkGroup = frame.model.getObjectByName('HourglassSparks')
      sparkGroup?.children.forEach((child, index) => {
        sparks.push({
          object: child,
          baseY: child.position.y,
          baseScaleY: child.scale.y,
          phase: index * 0.61,
        })
      })
      const stream = frame.model.getObjectByName('GlowingSandStream') as THREE.Mesh | undefined
      if (stream) emberMaterial = stream.material as THREE.MeshStandardMaterial
    },
    onFrame(frame) {
      const t = frame.elapsed
      const rig = frame.model.getObjectByName('HourglassRig')
      if (rig) {
        rig.rotation.y = Math.sin(t * 0.24) * 0.32 + frame.pointerX * 0.22
        rig.rotation.z = Math.sin(t * 0.38) * 0.035 - frame.pointerX * 0.035
        rig.position.y = Math.sin(t * 0.82) * 0.075
        rig.rotation.x = frame.pointerY * 0.06
      }
      const orbitA = frame.model.getObjectByName('HourglassOrbitA')
      const orbitB = frame.model.getObjectByName('HourglassOrbitB')
      if (orbitA) orbitA.rotation.z = orbitABaseZ + t * 0.2
      if (orbitB) orbitB.rotation.z = orbitBBaseZ - t * 0.145
      const sparkGroup = frame.model.getObjectByName('HourglassSparks')
      if (sparkGroup) sparkGroup.rotation.y = t * 0.085
      for (const spark of sparks) {
        spark.object.position.y = spark.baseY + Math.sin(t * 0.62 + spark.phase) * 0.12
        const pulse = 0.76 + 0.34 * Math.sin(t * 1.4 + spark.phase * 2.1)
        spark.object.scale.y = spark.baseScaleY * pulse
      }
      for (const mote of motes) {
        const progress = (t * 0.115 + mote.phase) % 1
        mote.object.position.y = 0.76 - progress * 1.48
        const swirl = mote.angle + t * 0.35 + progress * 1.6
        const taper = 0.42 + Math.sin(progress * Math.PI) * 0.75
        mote.object.position.x = Math.cos(swirl) * mote.radius * taper
        mote.object.position.z = Math.sin(swirl) * mote.radius * taper
      }
      if (emberMaterial) {
        emberMaterial.emissiveIntensity = 1.55 + Math.sin(t * 1.9) * 0.32
      }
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
  <div class="hourglass-stage" :class="{ 'is-ready': !loading && !failed }" aria-hidden="true">
    <div class="hourglass-stage__glow" />
    <div ref="mount" class="hourglass-stage__mount" />
    <div v-if="failed" class="hourglass-stage__fallback">
      <span>⧗</span>
    </div>
  </div>
</template>
