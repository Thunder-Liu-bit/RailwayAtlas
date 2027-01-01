<script setup lang="ts">
import { onMounted, shallowRef } from 'vue'
import { ChevronRight } from '@lucide/vue'
import { name, open, query, remember, type Route } from './state'
import { duration, time, day, type Trip } from './domain'
import Favorite from './Favorite.vue'
const {route} = defineProps<{route:Route}>()
const trip = shallowRef<Trip>()
onMounted(async () => {
  const t = trip.value = await query('detail',route.a!)
  remember({page:'detail',a:t.id,text:t.numbers})
})
</script>
<template>
  <div v-if="trip" class="flow">
    <section class="panel box">
      <div class="spread"><h2 class="number">{{ trip.numbers }}</h2><Favorite :item="{page:'detail',a:trip.id,text:trip.numbers}"/></div>
      <h3>{{ name(trip.origin) }} → {{ name(trip.end) }}</h3>
      <small>{{ trip.count }} 站 · 全程 {{ duration(trip.arrival-trip.departure) }} · {{ trip.kind }} · {{ trip.id }}</small>
      <p v-if="route.i!=null && route.j!=null && route.j>route.i" class="banner">所选区间 {{ name(trip.stops[route.i].code) }} → {{ name(trip.stops[route.j].code) }} · {{ duration(trip.stops[route.j].arr!-trip.stops[route.i].dep!) }}</p>
      <p v-else-if="route.i!=null" class="banner">查询站 {{ name(trip.stops[route.i].code) }} · 第 {{ route.i+1 }} 站</p>
    </section>
    <section class="panel timeline">
      <div class="timehead"><span>站序 / 车站</span><span>到达</span><span>发车</span></div>
      <template v-for="(s,i) in trip.stops" :key="i">
        <div class="change" v-if="i && s.number !== trip.stops[i-1].number">换号为 {{ s.number }}</div>
        <button class="stop" :class="{highlight:route.i!=null && route.j!=null && i>=route.i && i<=route.j}"
          @click="open({page:'calls',a:s.code})">
          <span class="seq">{{ i+1 }}</span>
          <span><b>{{ name(s.code) }}</b><small>{{ s.number }} · {{ s.code }}</small></span>
          <span class="clock">{{ time(s.arr) }}<small>{{ day(s.arr) }}</small></span>
          <span class="clock">{{ time(s.dep) }}<small>{{ day(s.dep) }}</small></span>
          <ChevronRight :size="14"/>
          <small class="elapsed">{{ i===0?'始发':(i===trip.count-1?'终到':'停留 '+(s.dep!-s.arr!)+' 分钟')+' · 累计 '+duration(s.arr!-trip.departure) }}</small>
        </button>
      </template>
    </section>
  </div>
</template>
