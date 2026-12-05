<script setup lang="ts">
import { ref, watch } from 'vue'
import type { SocialPerson } from './bridge'

const props = defineProps<{ person: SocialPerson }>()
const failed = ref(false)
watch(() => props.person.avatar, () => { failed.value = false })
</script>

<template>
  <span class="social-avatar" aria-hidden="true">
    <img v-if="person.avatar && !failed" :src="person.avatar" alt="" loading="lazy" referrerpolicy="no-referrer" @error="failed = true">
    <span v-else>{{ Array.from(person.name)[0] }}</span>
  </span>
</template>

<style scoped>
.social-avatar {
  display: grid; flex: none; place-items: center; width: 39px; height: 39px; overflow: hidden;
  border-radius: 50%; background: var(--violet-light); color: var(--violet); font-weight: 760;
}
.social-avatar img { width: 100%; height: 100%; object-fit: cover; }
</style>
