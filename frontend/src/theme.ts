import { ref, watch } from 'vue'

export type AppearanceMode = 'light' | 'dark' | 'system'

const storageKey = 'lodestone.appearance'

function readAppearance(): AppearanceMode {
  try {
    const saved = window.localStorage.getItem(storageKey)
    if (saved === 'light' || saved === 'dark') return saved
  } catch {
    // The appearance still works when the WebView denies access to storage.
  }
  return 'system'
}

export const appearanceMode = ref(readAppearance())

export function initializeAppearance() {
  const systemAppearance = window.matchMedia('(prefers-color-scheme: dark)')
  const root = document.documentElement
  const themeColor = document.querySelector('meta[name="theme-color"]')

  function applyAppearance() {
    const mode = appearanceMode.value
    const systemMode = systemAppearance.matches ? 'dark' : 'light'
    root.dataset.theme = mode === 'system' ? systemMode : mode
    themeColor?.setAttribute('content', getComputedStyle(root).getPropertyValue('--canvas').trim())
  }

  applyAppearance()
  systemAppearance.addEventListener('change', () => {
    if (appearanceMode.value === 'system') applyAppearance()
  })
  watch(appearanceMode, mode => {
    applyAppearance()
    try {
      window.localStorage.setItem(storageKey, mode)
    } catch {
      // Keep the choice for this session when storage is unavailable.
    }
  }, { flush: 'sync' })
}
