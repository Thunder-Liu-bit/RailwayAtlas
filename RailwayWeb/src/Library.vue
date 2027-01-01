<script setup lang="ts">
import { computed, ref } from 'vue'
import { Archive, Check, ChevronRight, CloudDownload, Download, FileUp, Info, RefreshCw, ShieldCheck, Smartphone, TrainFront } from '@lucide/vue'
import { active, checkUpdates, exportDb, library, offline, remote, usePack } from './state'
import { dateText } from './domain'
const picker = ref<HTMLInputElement>()
const chosen = ref('')
const selected = computed(() => remote.value.find(x => x.sha256 === chosen.value) ?? remote.value[0])
const count = (n:number) => n.toLocaleString('zh-CN')
const size = (n:number) => (n / 1048576).toFixed(2) + ' MiB'
function importLocal() {
  const file = picker.value?.files?.[0]
  if (!file) return
  picker.value!.value = ''
  void usePack(file)
}
</script>

<template>
  <div class="flow">
    <section class="panel box" v-if="library.length">
      <h2>本机运行图 <small>{{ library.length }} 份</small></h2>
      <div class="installed" v-for="pack in library" :key="pack.id">
        <div class="line">
          <div class="grow"><b>{{ pack.meta.title }}</b>
            <small>{{ pack.source==='import'?'本地导入':'内置运行图' }} · {{ count(pack.trips) }} 趟 · {{ size(pack.size) }}</small>
          </div>
          <span class="tag green" v-if="pack.id===active?.id"><Check :size="14"/>使用中</span>
          <button v-else class="lightbtn" @click="usePack(pack)">启用</button>
        </div>
        <details>
          <summary>版本、来源及文件</summary>
          <p>{{ pack.filename }} · {{ pack.meta.version || '未标注版本' }}<template v-if="pack.meta.date"> · 始发日 {{ dateText(pack.meta.date) }}</template></p>
          <p>{{ pack.meta.author }} {{ pack.meta.description }}</p>
          <p>SHA-256 {{ pack.sha256 }}</p>
          <button class="link" @click="exportDb(pack)"><Download :size="16"/>导出原始 .db</button>
        </details>
      </div>
    </section>
    <section class="panel box downloads">
      <div class="spread"><h2>{{ active ? '下载运行图' : '中国铁路运行图' }}</h2>
        <button class="link" v-if="active || !remote.length" @click="checkUpdates"><RefreshCw :size="15"/>刷新目录</button>
        <span v-else class="secure"><ShieldCheck :size="16"/>SHA-256 校验</span>
      </div>
      <p v-if="!remote.length" class="muted">目录暂不可用，可联网刷新或直接导入本机文件。</p>
      <div role="radiogroup" aria-label="始发日" class="options">
        <button v-for="p in remote" :key="p.sha256" role="radio" :aria-checked="selected===p" class="pack"
          @click="chosen=p.sha256">
          <span class="tile"><Archive v-if="p.date==='20261224'"/><TrainFront v-else/></span>
          <span class="grow">
            <span class="date">{{ dateText(p.date) }}<em :class="{gray:p.date==='20261224'}">{{ p.date==='20261224'?'固定归档':'最新' }}</em></span>
            <small>数据截止 {{ dateText(p.cutoff) }}</small>
            <small>{{ count(p.trips) }} 趟列车 · {{ size(p.size) }}{{ library.some(x=>x.sha256===p.sha256)?' · 已下载':'' }}</small>
          </span>
          <span class="radio"><Check v-if="selected===p" :size="14" :stroke-width="3"/></span>
        </button>
      </div>
      <button v-if="selected" class="primary full" @click="usePack(selected)">
        <CloudDownload :size="20"/>{{ active ? '下载独立副本' : '下载并启用' }}
      </button>
      <p class="hint" v-if="active">新下载和导入的副本不会切换当前运行图。</p>
    </section>
    <input ref="picker" type="file" accept=".db,application/vnd.sqlite3,application/octet-stream" hidden @change="importLocal">
    <button class="panel line import" @click="picker?.click()">
      <span class="tile"><FileUp/></span>
      <span class="grow"><b>导入本地运行图</b><small>选择 RailwayAtlas 的 .db 文件</small></span><ChevronRight :size="19"/>
    </button>
    <div class="tips">
      <p><Info/>按列车始发日选图。数据截止日期取自上游快照版本，计划时刻不代表实时开行或可购票情况。</p>
      <p v-if="active"><Smartphone/>{{ offline?'程序已缓存，可离线使用。':'请保持联网，等待程序缓存完成。' }}清除网站数据可能移除本地运行图和收藏，请保留个人原件。</p>
      <details><summary>如何添加到手机主屏幕？</summary>
        <p>在 iPhone 的 Safari 中打开分享菜单，选择“添加到主屏幕”。Android 使用浏览器菜单中的“安装应用”或“添加到主屏幕”。建议先从主屏幕启动，再下载运行图。</p>
      </details>
      <details><summary>数据来源与开源许可</summary>
        <p>时刻数据来自 Jeremy Gao（wensimehrp）发布的 Chinese Railway GTFS，依 CC BY 4.0 提供。按始发日筛选、规范站码、处理跨日与换号、去重并转换为 SQLite，补充拼音和行政区划。非上游原版，未经上游背书。</p>
        <p v-for="p in remote" :key="p.date">{{ dateText(p.date) }} · {{ p.version }} · {{ count(p.stations) }} 座目录站 · {{ count(p.stops) }} 条停站</p>
        <a href="https://github.com/wensimehrp/chinese-railway-gtfs/releases">上游发布页</a> · <a href="https://creativecommons.org/licenses/by/4.0/">CC BY 4.0</a> · <a href="./notices/data.txt">署名声明</a> · <a href="./notices/licenses.txt">软件许可</a>
      </details>
    </div>
  </div>
</template>
