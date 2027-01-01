<script setup lang="ts">
import { computed, onMounted, ref, shallowRef, watch } from 'vue'
import { ArrowLeftRight, ArrowUpDown, ChevronRight, ExternalLink, History, SlidersHorizontal } from '@lucide/vue'
import { data, name, station, open, query, remember, recent, type Bookmark, type Route } from './state'
import { day, duration, exactOnly, role, time, trainKey, type Station, type Call, type Trip } from './domain'
import StationInput from './StationInput.vue'
import Favorite from './Favorite.vue'

const {route} = defineProps<{route:Route}>()
const single = route.page === 'calls'
const site = single ? station(route.a!) : null
const roles = ['始发','经过','终到']
const showRoles = ref([...roles])
const from = shallowRef<Station | undefined>(route.a ? station(route.a) : undefined)
const to = shallowRef<Station | undefined>(route.b ? station(route.b) : undefined)
const startField = ref<InstanceType<typeof StationInput>>()
const endField = ref<InstanceType<typeof StationInput>>()
const strict = ref(false)
const pair = computed(() => from.value && to.value && from.value !== to.value)
const expand = computed(() => pair.value && !exactOnly(from.value!,to.value!))
const result = shallowRef<Call[]>()
const searched = ref(false)
const message = ref('')
const recentRoutes = computed(() => recent.value.filter(x=>x.page==='direct').slice(0,5))
const bookmark = computed<Bookmark>(() => site
  ? {page:'calls',a:site.code,text:name(site.code)}
  : {page:'direct',a:from.value!.code,b:to.value!.code,text:name(from.value!.code)+' → '+name(to.value!.code)})
const scopes = ref([scope(),scope()])
function scope() { return {options:[] as Station[], codes:[] as string[], only:false, filter:''} }
function selected(n:number) {
  const s = scopes.value[n]
  return !expand.value || strict.value || s.only ? [(n===0?from:to).value!.code] : [...s.codes]
}
let version = 0
async function calculate() {
  const key = ++version
  const a = selected(0), b = selected(1)
  message.value = a.length && b.length ? '' : '请在两端各选至少一座车站'
  const list = await query('direct',{from:a,to:b})
  if (version===key) result.value = list
}
function reset() {
  version++
  message.value = ''
  result.value = undefined
  searched.value = false
}
watch([from,to], reset, {flush:'sync'})
function run() {
  if (!from.value) startField.value?.submit()
  if (!from.value) {message.value='请从候选中选定上车站';return}
  if (!to.value) endField.value?.submit()
  if (!to.value) {message.value='请从候选中选定下车站';return}
  if (!pair.value) {message.value='请指定不同的上下车站';return}
  scopes.value = [from.value,to.value].map(s => {
    const options = data.value!.stations.filter(x => x===s || (expand.value && x.city===s.city && x.province===s.province))
      .sort((a,b) => Number(b===s)-Number(a===s) || a.py.localeCompare(b.py))
    return {...scope(), options, codes:options.map(x=>x.code)}
  })
  searched.value = true
  remember(bookmark.value)
  void calculate()
}
function swap() {
  if (!from.value || !to.value) { message.value='请先选定两站';return }
  const again = searched.value
  const a = from.value
  from.value = to.value
  to.value = a
  if (again) run()
}
onMounted(async () => {
  if (site) {
    remember(bookmark.value)
    result.value = await query('station',site.code)
  } else if (pair.value) run()
})
const sort = ref('default')
const desc = ref(false)
const limit = ref(40)
const sorts = [['default',single?'本站时刻':'匹配优先'],['number','车次'],['dep','发车时间'],['arr','到达时间'],
  ['origin','始发站'],['end','终到站'],['start','始发时间'],['finish','终到时间'],['total','全程历时'],
  ...single?[]:[['ride','区间历时'],['from','上车站'],['to','下车站']]]
const value = (r:Call) => {
  const t = r.trip
  switch (sort.value) {
    case 'number': return trainKey(t.numbers)
    case 'dep': return r.from.dep ?? Infinity
    case 'arr': return r.to.arr ?? Infinity
    case 'origin': return name(t.origin)
    case 'end': return name(t.end)
    case 'from': return name(r.from.code)
    case 'to': return name(r.to.code)
    case 'start': return t.departure
    case 'finish': return t.arrival
    case 'total': return t.arrival-t.departure
    case 'ride': return r.to.arr!-r.from.dep!
    default: return (r.from.dep ?? r.from.arr!)%1440 + (single?0:
      (r.from.code===from.value!.code?0:2880)+(r.to.code===to.value!.code?0:1440))
  }
}
const sorted = computed(() => {
  const [s,e] = scopes.value
  return (result.value ?? []).filter(r => single ? showRoles.value.includes(role(r.i,r.trip.count)) :
    (!s.filter || role(r.i,r.trip.count)===s.filter) && (!e.filter || role(r.j,r.trip.count)===e.filter))
    .sort((a,b) => {
      const x=value(a), y=value(b)
      return (desc.value?-1:1)*(typeof x === 'string'?x.localeCompare(String(y),'zh'):x-Number(y))
    })
})
watch(sorted, () => limit.value = 40)
const loaded = shallowRef(new Map<string,Trip>())
async function via(id:string) {
  if (loaded.value.has(id)) return
  const t = await query('detail',id)
  loaded.value = new Map(loaded.value).set(id,t)
}
function view(r:Call) {
  open({page:'detail',a:r.trip.id,i:r.i,j:r.j})
}
</script>

<template>
  <div class="flow">
    <section v-if="site" class="panel box">
      <div class="spread"><h2 class="number">{{ site.name }} <code>{{ site.code }}</code></h2><Favorite :item="bookmark"/></div>
      <div class="spread"><small>{{ site.province }} · {{ site.city }} · {{ site.py }}</small>
        <a class="link" :href="'https://www.baidu.com/s?ie=UTF-8&wd='+encodeURIComponent(site.name)" target="_blank" rel="noopener noreferrer">搜索归属<ExternalLink :size="13"/></a>
      </div>
      <div class="roles"><label v-for="r in roles" :key="r"><input type="checkbox" :value="r" v-model="showRoles">{{ r }}</label></div>
    </section>
    <section class="panel box" v-else>
      <div class="pair">
        <StationInput ref="startField" title="上车站" :value="from" @choose="s=>from=s"/>
        <button class="iconbtn exchange" aria-label="交换两站" @click="swap"><ArrowLeftRight :size="19"/></button>
        <StationInput ref="endField" title="下车站" :value="to" @choose="s=>to=s"/>
      </div>
      <div class="spread">
        <label class="check"><input type="checkbox" v-model="strict" :disabled="!!pair && !expand" @change="searched && calculate()">严格指定两站</label>
        <Favorite v-if="searched" :item="bookmark"/>
      </div>
      <button class="primary full" @click="run">查询直达列车</button>
      <details v-if="searched" class="filters">
        <summary><SlidersHorizontal :size="15"/> 范围与角色 · 上车 {{ selected(0).length }} 站 / 下车 {{ selected(1).length }} 站</summary>
        <div v-for="(s,n) in scopes" :key="n">
          <div class="spread"><b>{{ n?'下车':'上车' }}范围</b>
            <select v-model="s.filter" :aria-label="n?'下车角色':'上车角色'"><option value="">不限角色</option><option v-for="r in roles" :key="r">{{ r }}</option></select>
          </div>
          <label class="check" v-if="expand && !strict"><input type="checkbox" v-model="s.only" @change="calculate">仅 {{ name((n?to:from)!.code) }}</label>
          <div class="checklist" v-if="expand && !strict && !s.only">
            <label v-for="x in s.options" :key="x.code"><input type="checkbox" :value="x.code" v-model="s.codes" @change="calculate">{{ name(x.code) }}</label>
          </div>
        </div>
      </details>
      <p class="muted" v-if="message">{{ message }}</p>
    </section>
    <section v-if="!site && !searched && recentRoutes.length" class="panel box">
      <h2><History/>最近查询</h2><div class="chips"><button v-for="(r,i) in recentRoutes" :key="i" @click="open(r)">{{ r.text }}</button></div>
    </section>
    <p v-if="!site && !searched" class="hint">跨城市时默认包含两端同城车站，可在查询后分别调整范围。勾选严格模式仅查指定两站。</p>
    <section v-if="result">
      <div class="spread tools">
        <b>{{ sorted.length }} 条{{ single?'停站记录':'直达区间' }}</b>
        <div class="line"><select v-model="sort" aria-label="排序方式"><option v-for="[v,title] in sorts" :key="v" :value="v">{{ title }}</option></select>
          <button class="iconbtn" aria-label="切换升降序" :aria-pressed="desc" @click="desc=!desc"><ArrowUpDown :size="17"/></button></div>
      </div>
      <div class="panel rows">
        <p v-if="!sorted.length" class="empty">{{ !result.length && single ? '该站在这份运行图中没有停靠列车' : '暂无符合条件的记录' }}</p>
        <article class="call" v-for="r in sorted.slice(0,limit)" :key="JSON.stringify([r.trip.id,r.i,r.j])">
          <button class="spread rowtitle" @click="view(r)">
            <strong>{{ r.trip.numbers }}</strong>
            <em v-if="single">{{ role(r.i,r.trip.count) }}</em>
            <em v-else>{{ duration(r.to.arr!-r.from.dep!) }}</em>
            <ChevronRight :size="17"/>
          </button>
          <div class="times" v-if="single">
            <button @click="view(r)"><small>到达</small>{{ time(r.from.arr) }} <sup>{{ day(r.from.arr) }}</sup></button>
            <button @click="view(r)"><small>发车</small>{{ time(r.from.dep) }} <sup>{{ day(r.from.dep) }}</sup></button>
          </div>
          <div v-else class="times">
            <button @click="open({page:'calls',a:r.from.code})"><small>{{ name(r.from.code) }}</small>{{ time(r.from.dep) }} <sup>{{ day(r.from.dep) }}</sup></button>
            <button @click="open({page:'calls',a:r.to.code})"><small>{{ name(r.to.code) }}</small>{{ time(r.to.arr) }} <sup>{{ day(r.to.arr) }}</sup></button>
          </div>
          <div class="endpoints">
            <button @click="open({page:'calls',a:r.trip.origin})">{{ name(r.trip.origin) }} {{ time(r.trip.departure) }}{{ day(r.trip.departure) }}</button> →
            <button @click="open({page:'calls',a:r.trip.end})">{{ name(r.trip.end) }} {{ time(r.trip.arrival) }}{{ day(r.trip.arrival) }}</button>
            <span>全程 {{ duration(r.trip.arrival-r.trip.departure) }}</span>
          </div>
          <details v-if="!single && r.j-r.i>1" @toggle="via(r.trip.id)">
            <summary>区间经停 {{ r.j-r.i-1 }} 站</summary>
            <p>{{ loaded.get(r.trip.id)?.stops.slice(r.i+1,r.j).map(s=>name(s.code)).join('、') }}</p>
          </details>
        </article>
        <button class="more" v-if="sorted.length>limit" @click="limit+=40">加载更多</button>
      </div>
    </section>
  </div>
</template>
