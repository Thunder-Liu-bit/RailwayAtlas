<script setup lang="ts">
import { computed } from 'vue'
import { ArrowLeft, ChevronDown, CircleCheck, Clock3, Compass, Database, LoaderCircle, MapPin, Route, TrainFront, X } from '@lucide/vue'
import { active, busy, current, loading, notice, offline, open, problem, routes, tab, titles } from './state'
import { dateText } from './domain'
import Library from './Library.vue'
import Search from './Search.vue'
import Calls from './Calls.vue'
import Detail from './Detail.vue'
import Explore from './Explore.vue'

const tabs = [
  ['station','车站',MapPin],['train','车次',TrainFront],['direct','站站',Route],
  ['explore','探索',Compass],['manage','管理',Database],
] as const
const views = {station:Search, train:Search, direct:Calls, explore:Explore, manage:Library,
  detail:Detail, calls:Calls, regions:Explore, ranks:Explore, saved:Explore}
const hero = computed(() => !active.value || routes.value.length === 1)
const captions: Record<string,string> = {
  station:'查看本站所有停靠列车', train:'全程停站与换号时刻', direct:'查询两站间的直达列车',
  explore:'浏览车站与列车排行', manage:'本地存储，随时切换',
}
const subtitle = computed(() => active.value ? captions[current.value.page] : '按始发日期选择，离线可查')
function back() { history.back() }
</script>

<template>
  <div v-if="loading" class="splash"><img src="/mark.svg" alt="" width="72"><b>铁道图志</b><span>正在打开离线时刻表…</span></div>
  <div v-else class="shell" :class="{signed:active}">
    <header v-if="hero" class="hero">
      <div class="scene"></div>
      <div class="wide">
        <div class="brandline">
          <strong><img src="/mark.svg" alt="" width="29" height="29">铁道图志</strong>
          <button v-if="active" @click="open({page:'manage'})" class="edition" :disabled="current.page==='manage'">
            <i></i>{{ dateText(active.meta.date) || active.meta.title }}<span v-if="active.source==='official'">始发</span><ChevronDown :size="15"/>
          </button>
          <span v-else class="latin">RAILWAY ATLAS</span>
        </div>
        <h1>{{ active ? titles[current.page] : '选择运行图' }}</h1>
        <p>{{ subtitle }}</p>
      </div>
    </header>
    <header v-else class="subhead">
      <div class="wide"><button aria-label="返回" class="iconbtn" @click="back"><ArrowLeft/></button>
        <h1>{{ titles[current.page] }}</h1>
        <span>{{ dateText(active?.meta.date || '') }}</span>
      </div>
    </header>
    <main class="wide" :class="{over:hero}">
      <div v-if="problem" role="alert" class="error">{{ problem }}<button class="iconbtn" @click="problem=''" aria-label="关闭提示"><X/></button></div>
      <Library v-if="!active"/>
      <template v-else>
        <component v-for="(r,i) in routes" :is="views[r.page]" :key="active.id+'-'+r.page+'-'+i"
          v-show="i===routes.length-1" :route="r"/>
      </template>
      <footer v-if="active && current.page!=='manage'">
        <span v-if="offline"><CircleCheck :size="14"/> 离线可用</span><span v-else><Clock3 :size="14"/> 离线资源未就绪</span>
        <span>计划时刻仅供参考</span>
      </footer>
    </main>
    <nav v-if="active" aria-label="主导航">
      <div class="wide"><button v-for="[id,text,icon] in tabs" :key="id" @click="tab(id)"
        :aria-current="routes[0].page===id?'page':undefined">
        <component :is="icon" :size="23"/>{{ text }}
      </button></div>
    </nav>
    <div class="veil" v-if="busy"><div role="status"><LoaderCircle class="spin"/>{{ busy }}</div></div>
    <div v-if="notice" class="toast" role="status">{{ notice }}</div>
  </div>
</template>
