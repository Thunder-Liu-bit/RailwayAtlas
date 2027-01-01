<script setup lang="ts">
import { computed, onMounted, ref, shallowRef, watch } from 'vue'
import { ArrowUpDown, ChartNoAxesColumn, ChevronRight, Map, Star } from '@lucide/vue'
import { data, favorites, label, name, open, query, type Route } from './state'
import { day, time, trainKey, duration, type Ranking } from './domain'
import Favorite from './Favorite.vue'

const { route } = defineProps<{route:Route}>()
const sections = [
  ['regions','省市查车站','逐级浏览行政区与车站',Map],
  ['ranks','全车次排行榜','始发、终到、历时与停站数',ChartNoAxesColumn],
  ['saved','我的收藏','当前运行图的车站、车次和区间',Star],
] as const
const order = (a:string,b:string) => a.localeCompare(b,'zh-CN')
const provinces = computed(() => data.value!.regions.map(r=>r[0]).sort(order))
const cities = computed(() => [...data.value!.regions.find(r=>r[0]===route.a)![1]].sort(order))
const matches = computed(() => data.value!.stations.filter(s => s.province===route.a && s.city===route.b).sort((a,b)=>order(a.name,b.name)))
const rows = shallowRef<Ranking[]>([])
onMounted(async () => {
  if (route.page === 'ranks') rows.value = await query('rankings',null)
})
const stats = computed(() => {
  const list = rows.value
  if (!list.length) return []
  return [
    ['最早始发',list.reduce((a,b)=>a.departure<=b.departure?a:b)],
    ['最晚始发',list.reduce((a,b)=>a.departure>=b.departure?a:b)],
    ['历时最长',list.reduce((a,b)=>a.arrival-a.departure>=b.arrival-b.departure?a:b)],
  ] as const
})
const sort = ref('车次'), desc = ref(false), limit = ref(40), kind = ref('')
const kinds = computed(() => [...new Set(rows.value.map(t=>t.kind))].filter(Boolean).sort(order))
const keys = ['车次','列车类型','始发站','始发时间','终到站','终到时间','全程历时','停站数','途经地区']
function key(t:Ranking) {
  switch(sort.value) {
    case '列车类型': return t.kind
    case '始发站': return name(t.origin)
    case '始发时间': return t.departure
    case '终到站': return name(t.end)
    case '终到时间': return t.arrival
    case '全程历时': return t.arrival-t.departure
    case '停站数': return t.count
    case '途经地区': return t.areas
    default: return trainKey(t.numbers)
  }
}
const sorted = computed(() => rows.value.filter(t=>!kind.value || kind.value===t.kind).map(t=>({t,k:key(t)}))
  .sort((a,b)=>(desc.value?-1:1)*(typeof a.k==='string'?order(a.k,String(b.k)):a.k-Number(b.k)) || a.t.departure-b.t.departure))
watch(sorted,()=>limit.value=40)
</script>

<template>
  <div class="flow">
    <section v-if="route.page==='explore'" class="panel box">
      <button v-for="[page,title,desc,icon] in sections" :key="page" class="rowbtn" @click="open({page})">
        <span class="tile"><component :is="icon"/></span><span class="grow"><b>{{ title }}</b><small>{{ desc }}</small></span><ChevronRight/>
      </button>
    </section>
    <section v-else-if="route.page==='saved'" class="panel box">
      <p v-if="!favorites.length" class="empty">在车站、车次或站站查询结果页点星标，即可收藏到当前运行图。</p>
      <div v-for="(r,i) in favorites" class="line" :key="i">
        <button class="rowbtn grow" @click="open(r)"><em>{{ r.page==='detail'?'车次':r.page==='calls'?'车站':'站站' }}</em>{{ r.text }}</button>
        <Favorite :item="r"/>
      </div>
    </section>
    <section v-else-if="route.page==='regions'" class="panel box">
      <template v-if="!route.a">
        <h2>省级单位与境外地区</h2>
        <p v-if="!provinces.length" class="empty">暂无省级单位</p>
        <div class="places"><button v-for="p in provinces" :key="p" @click="open({page:'regions',a:p})">{{ p }}</button></div>
      </template>
      <template v-else-if="!route.b">
        <h2>{{ route.a }} · {{ cities.length }} 个下辖区划</h2>
        <p v-if="!cities.length" class="empty">本包尚未收录下辖行政区。</p>
        <div class="places"><button v-for="c in cities" :key="c" @click="open({page:'regions',a:route.a,b:c})">{{ c }}</button></div>
      </template>
      <template v-else>
        <h2>{{ route.a }} · {{ route.b }}</h2>
        <p v-if="!matches.length" class="empty">本运行图已收录该行政区，共 0 座车站。</p>
        <button v-for="s in matches" :key="s.code" class="rowbtn" @click="open({page:'calls',a:s.code})">
          <span class="grow">{{ label(s) }}</span><code>{{ s.code }}</code><ChevronRight/>
        </button>
      </template>
    </section>
    <template v-else>
      <div v-if="stats.length" class="quick stats panel">
        <button v-for="[title,t] in stats" :key="title" @click="open({page:'detail',a:t.id})">
          <small>{{ title }}</small><b>{{ t.numbers }}</b>
          <small>{{ title==='历时最长'?duration(t.arrival-t.departure):day(t.departure)+time(t.departure) }}</small>
        </button>
      </div>
      <div class="spread tools"><b>{{ sorted.length }} 趟</b>
        <div class="line">
          <select v-model="kind" aria-label="列车类型"><option value="">全部类型</option><option v-for="k in kinds" :key="k">{{ k }}</option></select>
          <select v-model="sort" aria-label="排行方式"><option v-for="k in keys" :key="k">{{ k }}</option></select>
          <button class="iconbtn" @click="desc=!desc" :aria-pressed="desc" aria-label="切换升降序"><ArrowUpDown :size="17"/></button>
        </div>
      </div>
      <section class="panel rows">
        <p v-if="!data!.trips" class="empty">本包暂无列车</p>
        <button class="rowbtn rank" v-for="({t},i) in sorted.slice(0,limit)" :key="t.id" @click="open({page:'detail',a:t.id})">
          <code>{{ i+1 }}</code>
          <div class="grow">
            <div class="spread"><strong>{{ t.numbers }} · {{ t.kind }}</strong><small>{{ t.count }} 站 · {{ duration(t.arrival-t.departure) }}</small></div>
            <p>{{ name(t.origin) }} {{ time(t.departure) }}{{ day(t.departure) }} → {{ name(t.end) }} {{ time(t.arrival) }}{{ day(t.arrival) }}</p>
            <small>{{ t.areas }}</small>
          </div>
        </button>
        <button v-if="sorted.length>limit" class="more" @click="limit+=40">加载更多</button>
      </section>
    </template>
  </div>
</template>
