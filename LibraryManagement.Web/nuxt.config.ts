export default defineNuxtConfig({
  compatibilityDate: '2026-12-17',
  devtools: { enabled: false },
  telemetry: false,
  css: [
    '@fontsource-variable/cormorant-garamond/wght.css',
    '@fontsource-variable/cormorant-garamond/wght-italic.css',
    '@fontsource-variable/manrope/index.css',
    '@fontsource-variable/noto-serif-sc/index.css',
    '@fontsource-variable/noto-sans-sc/index.css',
    '~/assets/css/main.css',
  ],
  // Aspire 动态分配端口后通过 PORT 注入；本地直接 npm run dev 时回退到 3000。
  devServer: { host: '127.0.0.1', port: Number(process.env.PORT) || 3000 },
  typescript: { strict: true, typeCheck: false },
  runtimeConfig: {
    // Server-only. Override with NUXT_API_BASE when the API is not on the default profile port.
    apiBase: 'http://localhost:5232',
  },
  nitro: {
    experimental: { websocket: false },
  },
  app: {
    head: {
      title: 'Astral Folio · 星卷图书馆',
      htmlAttrs: { lang: 'zh-CN' },
      meta: [
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
        { name: 'theme-color', content: '#0b1324' },
        { name: 'description', content: '星卷图书馆——在书页与星辰之间，找到下一本值得阅读的书。' },
      ],
    },
  },
})
