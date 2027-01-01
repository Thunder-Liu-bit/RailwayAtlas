export interface Metadata {
  title: string
  date: string
  author: string
  version: string
  description: string
}
export interface Station {
  code: string
  name: string
  py: string
  short: string
  province: string
  city: string
  count: number
}
export interface Catalog {
  meta: Metadata
  regions: [string, string[]][]
  stations: Station[]
  trips: number
  stops: number
}
export interface Stop {
  code: string
  number: string
  arr: number | null
  dep: number | null
}
export interface Summary {
  id: string
  numbers: string
  kind: string
  origin: string
  end: string
  departure: number
  arrival: number
  count: number
}
export interface Trip extends Summary { stops: Stop[] }
export interface Ranking extends Summary { areas: string }
export interface Call {
  trip: Summary
  from: Stop
  to: Stop
  i: number
  j: number
}
export type Requests = {
  open: [ArrayBuffer, Catalog]
  station: [string, Call[]]
  train: [string, Summary[]]
  detail: [string, Trip]
  direct: [{ from: string[], to: string[] }, Call[]]
  rankings: [null, Ranking[]]
}
export type RequestName = keyof Requests
export type Message = { [K in RequestName]: { key: number, type: K, input: Requests[K][0] } }[RequestName]

export function time(m: number | null) {
  if (m === null) return '—'
  const two = (v: number) => String(v).padStart(2, '0')
  return two(Math.floor(m / 60) % 24) + ':' + two(m % 60)
}
export function day(m: number | null) {
  const n = Math.floor((m ?? 0) / 1440)
  return n === 0 ? '' : n === 1 ? '次日' : '+' + n + '日'
}
export function duration(m: number) {
  return (m < 60 ? '' : Math.floor(m / 60) + '小时') + (m % 60) + '分'
}
export function dateText(s: string) {
  return /^\d{8}$/.test(s) ? [s.slice(0,4), s.slice(4,6), s.slice(6)].join('.') : s
}
export const role = (index: number, count: number) => index === 0 ? '始发' : index === count - 1 ? '终到' : '经过'
export const exactOnly = (a: Station, b: Station) =>
  (a.city === b.city && a.province === b.province) ||
  [a,b].some(x => x.city === '老挝' && x.province === '老挝（境外）')

export function trainKey(numbers: string) {
  const first = numbers.split('/')[0].toUpperCase()
  const digits = first.match(/\d+$/)?.[0] ?? ''
  const prefix = first.slice(0, first.length - digits.length)
  const i = ['G','D','C','Z','T','K','S','Y','L','N','V'].indexOf(prefix)
  const n = digits.replace(/^0+/, '')
  return [(i < 0 ? 20 : i + 1).toString().padStart(2,'0'), prefix, n.length.toString().padStart(10,'0'), n, numbers].join(':')
}

// Keep all plausible matches visible. An exact station name can still have several codes.
export function suggest(stations: Station[], term: string) {
  const word = term.trim().toLowerCase()
  if (!word) return []
  function score(s: Station) {
    if (s.code === term.trim()) return 0
    if (s.name.toLowerCase() === word) return 1
    const code = s.code.toLowerCase(), py = s.py.toLowerCase(), short = s.short.toLowerCase()
    if (code === word || s.name.toLowerCase() + '站' === word) return 2
    if (py === word || short === word) return 3
    if (s.name.toLowerCase().startsWith(word)) return 4
    if (s.name.toLowerCase().includes(word)) return 5
    if ([code, py, short].some(part => part.startsWith(word))) return 6
    return 7
  }
  return stations.map(station => ({ station, score: score(station) }))
    .filter(x => x.score < 7).sort((a,b) => a.score - b.score || b.station.count - a.station.count)
}
