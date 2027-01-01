<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { MapPin, X } from '@lucide/vue'
import { data, label } from './state'
import { suggest, type Station } from './domain'
const props = defineProps<{ title:string, value?: Station, single?: boolean }>()
const emit = defineEmits<{choose:[station?:Station]}>()
const text = ref('')
const input = ref<HTMLInputElement>()
const focused = ref(false)
const limit = ref(20)
const matches = computed(() => suggest(data.value!.stations,text.value))
watch(() => props.value, s => {
  if (s) text.value = label(s)
}, {immediate:true})
function pick(s: Station) {
  focused.value = false
  text.value = label(s)
  emit('choose',s)
  input.value?.blur()
}
function submit() {
  if (props.value) return props.value
  const [a,b] = matches.value
  if (a && (!b || (a.score < b.score && a.score <= 3))) {
    pick(a.station)
    return a.station
  }
  input.value?.focus()
}
function changed() {
  emit('choose',undefined)
  limit.value = 20
  focused.value = true
}
function blur(e: FocusEvent) {
  const container = e.currentTarget as HTMLElement
  if (!container.contains(e.relatedTarget as Node)) focused.value = false
}
defineExpose({submit})
</script>

<template>
  <div class="picker" @focusout="blur">
    <div class="field" :class="{single}">
      <MapPin v-if="single" :size="19"/>
      <input ref="input" type="text" :aria-label="title" :placeholder="single?'站名 / 拼音 / 简拼 / 电报码':title" v-model="text"
        autocomplete="off" autocapitalize="off" @input="changed" @focus="focused=true; input?.select()"
        @keydown.enter="e => { if (!e.isComposing) { e.preventDefault(); submit() } }" @keydown.esc="focused=false">
      <button v-if="text" class="mini" :aria-label="'清空'+title" @click="text=''; changed(); input?.focus()"><X :size="16"/></button>
    </div>
    <div v-if="focused && text.trim() && !value" class="suggestions" @mousedown.prevent>
      <p v-if="!matches.length">未找到该站，请检查站名或电报码。</p>
      <button v-for="{station:s} in matches.slice(0,limit)" :key="s.code" class="line" @click="pick(s)">
        <strong>{{ s.name }}</strong><code>{{ s.code }}</code><small>{{ s.province }} · {{ s.city }}</small>
      </button>
      <button v-if="limit<matches.length" class="link" @click="limit+=40">更多候选</button>
    </div>
  </div>
</template>
