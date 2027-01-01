import { computed, ref, shallowRef } from 'vue'
import { catalog, digest, download, get, listPacks, Rail, save } from './storage'
import type { Pack, Remote } from './storage'
import type { Catalog, RequestName, Requests, Station } from './domain'

export const data = shallowRef<Catalog>()
export const active = shallowRef<Pack>()
export const library = shallowRef<Pack[]>([])
export const remote = shallowRef<Remote[]>([])
export const busy = ref('')
export const loading = ref(true)
export const offline = ref(false)
export const problem = ref('')
export const notice = ref('')
export const stationMap = computed(() => new Map(data.value?.stations.map(s => [s.code, s])))
export const station = (code: string) => stationMap.value.get(code)!
const ambiguous = computed(() => {
  const seen = new Set<string>(), duplicates = new Set<string>()
  for (const s of data.value?.stations ?? []) {
    if (seen.has(s.name)) duplicates.add(s.name)
    seen.add(s.name)
  }
  return duplicates
})
export function label(s: Station) {
  return s.name + (ambiguous.value.has(s.name) ? ' · ' + s.code : '')
}
export const name = (code: string) => label(station(code))
export function report(e: unknown) {
  problem.value = e instanceof Error ? e.name === 'QuotaExceededError' ? '设备存储空间不足，原运行图仍保留' : e.message : String(e)
}
let timer: number
export function tell(text: string) {
  clearTimeout(timer)
  notice.value = text
  timer = window.setTimeout(() => notice.value = '', 3200)
}

export const titles = { station:'车站查询', train:'车次查询', direct:'站站查询', explore:'探索', manage:'运行图管理',
  calls:'车站时刻表', detail:'列车时刻表', regions:'省市查车站', ranks:'全车次排行榜', saved:'我的收藏' }
export type Page = keyof typeof titles
export interface Route { page: Page, a?: string, b?: string, i?: number, j?: number }
export const routes = ref<Route[]>([{page:'station'}])
export const current = computed(() => routes.value[routes.value.length-1])
const scrolls: number[] = []
if ('scrollRestoration' in history) history.scrollRestoration = 'manual'
export function open(route: Route) {
  notice.value = ''
  scrolls.push(scrollY)
  history.pushState({depth:routes.value.length}, '')
  routes.value.push(route)
  window.scrollTo(0,0)
}
export function tab(page: Page) {
  notice.value = ''
  routes.value = [{page}]
  scrolls.length = 0
  history.replaceState({depth:0}, '')
  window.scrollTo(0,0)
}
window.addEventListener('popstate', () => {
  if (routes.value.length > 1) {
    routes.value.pop()
    const top = scrolls.pop() ?? 0
    requestAnimationFrame(() => window.scrollTo(0, top))
  } else if (active.value && current.value.page !== 'station') tab('station')
})
export interface Bookmark extends Route { text: string }
export const favorites = ref<Bookmark[]>([])
export const recent = ref<Bookmark[]>([])
export const same = (a: Route,b: Route) => a.page === b.page && a.a === b.a && a.b === b.b
function persist() {
  if (active.value) void save([['prefs:' + active.value.id, JSON.stringify([favorites.value,recent.value])]]).catch(report)
}
export function remember(item: Bookmark) {
  recent.value = [item,...recent.value.filter(x => !same(x,item))].slice(0,24)
  persist()
}
export function favorite(item: Bookmark) {
  if (favorites.value.some(x => same(item,x))) {
    favorites.value = favorites.value.filter(x => !same(item,x))
    tell('已取消收藏')
  } else {
    favorites.value.unshift(item)
    tell('已收藏到当前运行图')
  }
  persist()
}
let engine: Rail
export function query<K extends Exclude<RequestName,'open'>>(type: K, input: Requests[K][0]): Promise<Requests[K][1]> {
  return engine.ask(type,input)
}
async function readBytes(pack: Pack) {
  const bytes = await get<ArrayBuffer>('db:' + pack.id)
  if (!bytes || await digest(bytes) !== pack.sha256) throw new Error('本地运行图缺失或校验不符，请重新下载或导入')
  return bytes
}
export async function exportDb(pack: Pack) {
  try {
    const url = URL.createObjectURL(new Blob([await readBytes(pack)],{type:'application/vnd.sqlite3'}))
    const a = document.createElement('a')
    a.href = url
    a.download = pack.filename
    a.click()
    setTimeout(() => URL.revokeObjectURL(url),60000)
  } catch (e) { report(e) }
}
async function install(bytes: ArrayBuffer, input: Pack | Remote | File, activate: boolean, temporary = false) {
  if (new TextDecoder().decode(bytes.slice(0,16)) !== 'SQLite format 3\0')
    throw new Error('文件不是有效的 SQLite 运行图，请检查所选 .db')
  const candidate = new Rail()
  try {
    busy.value = '正在校验运行图…'
    const info = await candidate.ask('open',bytes)
    const existing = 'id' in input
    const local = input instanceof File
    const pack: Pack = existing ? input : {
      id: crypto.randomUUID(), source:local ? 'import' : 'official',
      filename:local ? input.name : input.path.slice(6),
      size:bytes.byteLength, sha256:local ? await digest(bytes) : input.sha256,
      meta:info.meta, trips:info.trips, stations:info.stations.length,
    }
    const entries: [string,unknown][] = []
    if (!existing) entries.push(['info:' + pack.id,pack],['db:' + pack.id,bytes])
    if (activate && !temporary) entries.push(['active',pack.id])
    const prefs = activate && await get<string>('prefs:' + pack.id)
    const [stars,history] = prefs ? JSON.parse(prefs) : [[],[]]
    if (entries.length) await save(entries)
    if (!existing) library.value = [pack,...library.value]
    if (activate) {
      engine?.close()
      engine = candidate
      active.value = pack
      data.value = info
      favorites.value = stars
      recent.value = history
      tab('station')
    } else {
      candidate.close()
      tell('已保存独立副本，当前运行图未切换')
    }
  } catch (e) {
    candidate.close()
    throw e
  }
}
export async function usePack(input: Remote | Pack | File) {
  if (busy.value) return
  problem.value = ''
  const fromDisk = 'id' in input
  try {
    busy.value = fromDisk ? '正在打开…' : input instanceof File ? '正在读取…' : '正在下载…'
    const bytes = fromDisk ? await readBytes(input) : input instanceof File ? await input.arrayBuffer() : await download(input)
    await install(bytes,input,fromDisk || !active.value)
    if (!fromDisk) void navigator.storage?.persist?.().catch(() => false)
  } catch (e) {
    if (e instanceof TypeError && !navigator.onLine) problem.value = '网络不可用，可直接启用本地运行图或导入 .db'
    else if (e instanceof TypeError && !fromDisk && !(input instanceof File)) problem.value = '无法下载运行图，请检查网络或改用本地导入。'
    else report(e)
  } finally { busy.value = '' }
}
export async function checkUpdates() {
  busy.value = '正在检查…'
  problem.value = ''
  try {
    remote.value = await catalog(true)
    tell('已刷新可下载的运行图')
  } catch { problem.value = '无法刷新目录，请联网后重试。本地运行图仍可使用。' }
  finally { busy.value = '' }
}
export async function start() {
  if (import.meta.env.PROD && 'serviceWorker' in navigator) {
    navigator.serviceWorker.register('./sw.js')
      .then(() => navigator.serviceWorker.ready).then(() => offline.value = true)
      .catch(() => tell('离线资源未就绪，请联网刷新'))
  }
  const remoteTask = catalog().then(list => remote.value = list).catch(() => {})
  try {
    library.value = await listPacks()
    const previous = await get<string>('active')
    if (previous) {
      const sorted = [...library.value].sort((a,b) => Number(b.id === previous) - Number(a.id === previous))
      for (const pack of sorted) {
        try {
          await install(await readBytes(pack),pack,true,pack.id !== previous)
          if (pack.id !== previous) problem.value = '上次的运行图不可用，已临时打开其他副本。默认选择未改变。'
          break
        } catch { problem.value = '上次的运行图不可用，请重新选择或导入。' }
      }
    }
  } catch (e) { report(e) }
  finally {
    if (!active.value) await remoteTask
    loading.value = false
    busy.value = ''
  }
}
