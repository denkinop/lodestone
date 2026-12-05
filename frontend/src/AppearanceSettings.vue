<script setup lang="ts">
import { computed, ref } from 'vue'
import { appearanceMode, type AppearanceMode } from './theme'
import UiIcon from './UiIcon.vue'

const modes = [
  { value: 'light', label: '浅色', icon: 'sun' },
  { value: 'dark', label: '深色', icon: 'moon' },
  { value: 'system', label: '跟随系统', icon: 'monitor' },
] as const
const selected = computed(() => modes.find(mode => mode.value === appearanceMode.value) ?? modes[2])
const menu = ref<HTMLDetailsElement>()
const trigger = ref<HTMLElement>()

function closeMenu() {
  if (menu.value) menu.value.open = false
  trigger.value?.focus()
}

function selectMode(mode: AppearanceMode) {
  appearanceMode.value = mode
  closeMenu()
}

function dismissWithEscape(event: KeyboardEvent) {
  if (!menu.value?.open) return
  event.preventDefault()
  event.stopPropagation()
  closeMenu()
}

function dismissOnBlur(event: FocusEvent) {
  const details = menu.value
  if (details?.open && !details.contains(event.relatedTarget as Node | null)) details.open = false
}
</script>

<template>
  <section class="settings-group" aria-labelledby="appearance-heading">
    <h2 id="appearance-heading" class="settings-group-heading">外观</h2>
    <div class="paper settings-row appearance-row">
      <h3 id="appearance-mode">选择模式</h3>
      <details ref="menu" class="appearance-menu" @keydown.esc="dismissWithEscape" @focusout="dismissOnBlur">
        <summary ref="trigger" class="secondary" aria-labelledby="appearance-mode appearance-current-mode">
          <UiIcon :name="selected.icon" :size="18" />
          <span id="appearance-current-mode">{{ selected.label }}</span>
          <UiIcon class="appearance-chevron" name="right" :size="14" />
        </summary>
        <ul class="appearance-options" aria-labelledby="appearance-mode">
          <li v-for="mode in modes" :key="mode.value">
            <button type="button" :aria-pressed="appearanceMode === mode.value" @click="selectMode(mode.value)">
              <UiIcon :name="mode.icon" :size="18" />
              {{ mode.label }}
              <UiIcon v-if="appearanceMode === mode.value" class="appearance-check" name="check" :size="17" />
            </button>
          </li>
        </ul>
      </details>
    </div>
  </section>
</template>

<style scoped>
.appearance-row { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
.appearance-row h3 { font-size: 1rem; }
.appearance-menu { position: relative; flex: none; }
.appearance-menu summary { list-style: none; cursor: pointer; }
.appearance-menu summary::-webkit-details-marker { display: none; }
.appearance-chevron { transform: rotate(90deg); }
.appearance-menu[open] .appearance-chevron { transform: rotate(-90deg); }
.appearance-options {
  position: absolute;
  z-index: 4;
  inset-block-start: calc(100% + 6px);
  inset-inline-end: 0;
  min-width: 176px;
  margin: 0;
  padding: 5px;
  list-style: none;
  background: var(--paper);
  border: 1px solid var(--line);
  border-radius: 16px;
  box-shadow: var(--floating-shadow);
}
.appearance-options button {
  display: flex;
  align-items: center;
  gap: 9px;
  width: 100%;
  min-height: 42px;
  padding: 6px 11px;
  border: 0;
  border-radius: var(--control-radius);
  background: transparent;
  text-align: start;
  white-space: nowrap;
}
.appearance-options button:hover, .appearance-options button:focus-visible { background: var(--surface); }
.appearance-options button:focus-visible { outline-offset: -2px; }
.appearance-check { margin-inline-start: auto; color: var(--blue); }
</style>
