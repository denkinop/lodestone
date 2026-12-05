<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import SocialAvatar from './SocialAvatar.vue'
import UiIcon from './UiIcon.vue'
import type { SocialPerson } from './bridge'

const props = defineProps<{ people: SocialPerson[]; searchLabel: string; paginationLabel: string }>()
const emit = defineEmits<{ select: [person: SocialPerson] }>()
const size = 5
const query = ref('')
const page = ref(1)
const filtered = computed(() => {
  const search = query.value.trim().toLocaleLowerCase()
  return props.people.filter(person => [person.name, person.world].some(field => field?.toLocaleLowerCase().includes(search)))
})
const pageCount = computed(() => Math.max(1, Math.ceil(filtered.value.length / size)))
const showing = computed(() => filtered.value.slice((page.value - 1) * size, page.value * size))
const pages = computed(() => {
  const first = Math.max(1, Math.min(page.value - 1, pageCount.value - 2))
  return Array.from({ length: Math.min(3, pageCount.value) }, (_, i) => first + i)
})

watch(query, () => { page.value = 1 })
watch(pageCount, count => { page.value = Math.min(page.value, count) })
</script>

<template>
  <label class="people-search">
    <UiIcon name="search" :size="17" />
    <input v-model="query" type="search" :aria-label="searchLabel" :placeholder="searchLabel" autocomplete="off">
  </label>
  <ul v-if="showing.length" class="people-list">
    <li v-for="person in showing" :key="person.id ?? `${person.name}/${person.world}`">
      <button v-if="person.id" class="person-row person-button" type="button" aria-haspopup="dialog" @click="emit('select', person)">
        <SocialAvatar :person="person" />
        <span class="person-copy"><strong>{{ person.name }}</strong><small v-if="person.world">{{ person.world }}</small></span>
      </button>
      <span v-else class="person-row">
        <SocialAvatar :person="person" />
        <span class="person-copy"><strong>{{ person.name }}</strong><small v-if="person.world">{{ person.world }}</small></span>
      </span>
    </li>
  </ul>
  <p v-else class="people-empty" role="status">{{ query.trim() ? '没有符合条件的角色。' : '暂时没有可显示的角色。' }}</p>
  <nav v-if="pageCount > 1" class="people-pagination" :aria-label="paginationLabel">
    <button type="button" aria-label="上一页" :disabled="page === 1" @click="page--"><UiIcon name="left" :size="15" /></button>
    <button v-for="number in pages" :key="number" type="button" :aria-current="number === page ? 'page' : undefined"
      :aria-label="`第 ${number} 页`" @click="page = number">{{ number }}</button>
    <button type="button" aria-label="下一页" :disabled="page === pageCount" @click="page++"><UiIcon name="right" :size="15" /></button>
  </nav>
</template>

<style scoped>
.people-search {
  display: flex; align-items: center; gap: 8px; padding: 0 11px; background: var(--surface);
  border: 1px solid var(--line); border-radius: var(--control-radius); color: var(--muted);
}
.people-search:focus-within { outline: 2px solid var(--blue); outline-offset: 2px; }
.people-search input { width: 100%; min-width: 0; min-height: 40px; border: 0; outline: 0; background: transparent; }
.people-search input::placeholder { color: var(--muted); }
.people-list { display: grid; gap: 3px; padding: 0; margin: 8px 0 0; list-style: none; }
.person-row {
  display: flex; align-items: center; gap: 10px; width: 100%; min-height: 52px; padding: 4px;
  text-align: left; background: transparent; border: 0; border-radius: var(--control-radius);
}
.person-button:hover { background: var(--surface); }
.person-copy { min-width: 0; overflow-wrap: anywhere; }
.person-copy strong, .person-copy small { display: block; }
.person-copy small, .people-empty { color: var(--muted); font-size: .84rem; }
.people-empty { padding: 12px 4px; }
.people-pagination { display: flex; justify-content: center; gap: 6px; margin-top: 9px; padding-top: 10px; border-top: 1px solid var(--line); }
.people-pagination button {
  display: grid; place-items: center; min-width: 34px; height: 34px; padding: 2px 4px;
  border: 0; border-radius: 48px; background: var(--surface); font-variant-numeric: tabular-nums;
}
.people-pagination button:hover:not(:disabled) { background: var(--control-hover); }
.people-pagination button[aria-current='page'] { color: var(--on-blue); background: var(--blue); font-weight: 750; }
.people-pagination button:disabled { opacity: .45; }
</style>
