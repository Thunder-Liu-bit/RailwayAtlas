<script setup lang="ts">
import { computed } from 'vue'
import { Star } from '@lucide/vue'
import { favorite, favorites, same, type Bookmark } from './state'
const props = defineProps<{item: Bookmark}>()
const on = computed(() => favorites.value.some(x => same(x,props.item)))
</script>

<template>
  <button class="iconbtn" :aria-label="on?'取消收藏':'收藏'" :aria-pressed="on" @click="favorite(item)">
    <Star :fill="on?'#ffa914':'none'" :color="on?'#ec9407':'currentColor'" :size="21"/>
  </button>
</template>
