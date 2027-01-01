<script setup lang="ts">
import { computed, ref, shallowRef } from 'vue'
import { ChartNoAxesColumn, ChevronRight, History, Landmark, Map, Search, Star, TrainFront } from '@lucide/vue'
import { data, favorites, label, name, open, query, recent, type Route } from './state'
import { day, time, type Summary } from './domain'
import StationInput from './StationInput.vue'
const props = defineProps<{route:Route}>()
const isTrain = props.route.page === 'train'
const stationInput = ref<InstanceType<typeof StationInput>>()
const term = ref('')
const hits = shallowRef<Summary[]>()
const items = computed(() => recent.value.filter(r => r.page === (isTrain?'detail':'calls')).slice(0,6))
const shortcuts = computed(() => [...data.value!.stations].sort((a,b) => b.count-a.count).slice(0,6))
async function findTrain() {
  const q = term.value.trim()
  if (!q) return
  const rows = await query('train',q)
  if (term.value.trim() !== q) return
  if (rows.length === 1) open({page:'detail',a:rows[0].id})
  else hits.value = rows
}
</script>
<template>
  <div class="flow">
    <section class="panel finder">
      <form v-if="isTrain" @submit.prevent="findTrain" class="searchrow">
        <label class="field single"><TrainFront :size="20"/><input v-model="term" aria-label="车次" placeholder="输入车次或分段车次号" @input="hits=undefined" enterkeyhint="search"></label>
        <button class="primary">查询</button>
      </form>
      <div class="searchrow" v-else>
        <StationInput ref="stationInput" title="车站" single @choose="s => s && open({page:'calls',a:s.code})"/>
        <button class="primary" @mousedown.prevent @click="stationInput?.submit()">查询</button>
      </div>
      <div class="inlineinfo"><span>{{ data!.stations.length.toLocaleString() }} 座车站</span>
        <span>{{ data!.trips.toLocaleString() }} 趟列车</span>
        <button class="link" @click="open({page:'manage'})">切换运行图<ChevronRight :size="14"/></button>
      </div>
    </section>
    <section v-if="hits" class="panel box">
      <h2>{{ hits.length?'同号列车 · '+hits.length+' 趟':'当前运行图没有该车次' }}</h2>
      <button class="rowbtn" v-for="t in hits" :key="t.id" @click="open({page:'detail',a:t.id})">
        <div class="grow"><b>{{ t.numbers }} · {{ name(t.origin) }} → {{ name(t.end) }}</b>
          <small>{{ day(t.departure) }} {{ time(t.departure) }} — {{ day(t.arrival) }} {{ time(t.arrival) }} · {{ t.id }}</small></div>
        <ChevronRight/>
      </button>
    </section>
    <section class="panel box" v-if="items.length">
      <h2><History/>最近查询</h2>
      <div class="chips"><button v-for="r in items" :key="r.a" @click="open(r)">{{ r.text }}</button></div>
    </section>
    <section v-if="!isTrain && shortcuts.length" class="panel box">
      <div class="spread"><h2><Landmark/>快速查站</h2><button class="link" @click="open({page:'regions'})">按省市查找<ChevronRight :size="14"/></button></div>
      <div class="quick"><button v-for="s in shortcuts" :key="s.code" @click="open({page:'calls',a:s.code})">
        <b>{{ label(s) }}</b><small>{{ s.count }} 条停站</small>
      </button></div>
    </section>
    <div class="shortlinks">
      <button v-if="isTrain" class="panel" @click="open({page:'ranks'})"><ChartNoAxesColumn/>车次排行<ChevronRight/></button>
      <button v-else class="panel" @click="open({page:'regions'})"><Map/>省市查站<ChevronRight/></button>
      <button class="panel" @click="open({page:'saved'})"><Star/>我的收藏<ChevronRight/></button>
    </div>
    <section v-if="isTrain && !hits" class="panel box">
      <h2><Search/>查找途中换号的列车</h2>
      <p class="muted">输入全程车次或斜杠分隔的任一车次号，都能查看完整停站表。同号的不同运行记录将分别列出。</p>
    </section>
    <section class="panel box" v-if="favorites.length">
      <h2>收藏快捷入口</h2>
      <div class="chips"><button v-for="(r,i) in favorites.slice(0,6)" :key="i" @click="open(r)">{{ r.text }}</button></div>
    </section>
  </div>
</template>
