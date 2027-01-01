import type { Database, SqlValue } from 'sql.js'
import type { Call, Catalog, Message, Station, Stop, Summary, Trip } from './domain.ts'

function check(ok: unknown, message: string): asserts ok {
  if (!ok) throw new Error(message)
}
function field(value: SqlValue) {
  check(typeof value === 'string' && value.trim(), '数据包中存在空编号或名称')
  return value
}
function minute(value: SqlValue) {
  if (value === null) return null
  check(typeof value === 'number' && Number.isInteger(value) && value >= 0 && value <= 2147483647, '时刻不是有效的累计分钟')
  return value
}
function summary({stops, ...info}: Trip): Summary { return info }

// Import only plain data tables. All SQL is fixed and the database is discarded after indexing.
export function readPack(db: Database) {
  const scalar = (sql: string) => db.exec(sql)[0]?.values[0]?.[0]
  function rows(sql: string, add: (r: SqlValue[]) => void) {
    const stmt = db.prepare(sql)
    try { while (stmt.step()) add(stmt.get()) } finally { stmt.free() }
  }
  db.run('pragma trusted_schema=off; pragma query_only=on')
  check(scalar('pragma user_version') === 1, '需要 RailwayAtlas 版本 1 数据包')
  check(!scalar("select count(*) from sqlite_master where type in ('view','trigger') or upper(sql) like 'CREATE VIRTUAL TABLE%'"), '数据包含不支持的视图、触发器或虚拟表')
  check(scalar('pragma quick_check') === 'ok' && scalar('pragma foreign_key_check') === undefined, '数据库损坏或引用失效')
  check(scalar('select count(*) from meta') === 1, '需要唯一的数据包标题')
  const stmt = db.prepare('select * from meta')
  stmt.step()
  const raw = stmt.getAsObject()
  stmt.free()
  const meta = { title: field(raw.title), author: String(raw.author ?? ''), version: String(raw.version ?? ''),
    description: String(raw.description ?? ''), date: String(raw.date ?? '') }

  const modern = !!scalar("select 1 from sqlite_master where type='table' and name='admin_province'")
  const areas = new Map<string, Set<string>>()
  if (modern) rows('select province from admin_province', ([p]) => areas.set(field(p), new Set()))
  function addCity(province: string, city: string) {
    if (!areas.has(province)) {
      check(!modern, '缺少省级单位 ' + province)
      areas.set(province, new Set())
    }
    areas.get(province)!.add(city)
  }
  const provinceOf = (p: string,c: string) => !modern && p === '境外' && c === '老挝' ? '老挝（境外）' : p
  rows('select province,city from admin_city', ([p,c]) => addCity(provinceOf(field(p),field(c)),field(c)))
  const stations = new Map<string, Station>()
  const codes = new Set<string>()
  rows('select code,name,py,short,province,city from station', r => {
    const code = field(r[0]), name = field(r[1]), city = field(r[5]), province = provinceOf(field(r[4]), city)
    check(!codes.has(code.toUpperCase()) && typeof r[2] === 'string' && typeof r[3] === 'string', '电报码重复或车站资料不完整 ' + code)
    if (!modern && r[4] === '境外' && city === '老挝') addCity(province, city)
    check(areas.get(province)?.has(city), '车站缺少所属行政区 ' + code)
    codes.add(code.toUpperCase())
    stations.set(code, {code, name, py:r[2], short:r[3], province, city, count:0})
  })

  const services = new Map<string, Trip>()
  const index = new Map<string, {trip: Trip, i: number}[]>()
  rows('select id,numbers,kind from trip', r => {
    const id = field(r[0])
    check(!services.has(id) && typeof r[2] === 'string', '运行编号重复或车次资料不完整 ' + id)
    services.set(id, {id, numbers:field(r[1]), kind:r[2], origin:'', end:'', departure:0, arrival:0, count:0, stops:[]})
  })
  let stops = 0
  rows('select id,seq,code,arr,dep,number,typeof(seq),typeof(arr),typeof(dep) from stop order by id,seq', r => {
    const trip = services.get(field(r[0])), code = field(r[2]), station = stations.get(code)
    check(trip && station, '停站引用了不存在的车次或车站')
    const i = trip.stops.length
    const arr = minute(r[3]), dep = minute(r[4]), prev = trip.stops[i-1]?.dep
    check(r[6] === 'integer' && r[1] === i && (arr === null || r[7] === 'integer') && (dep === null || r[8] === 'integer')
      && (i === 0 ? arr === null : prev != null && arr !== null && arr >= prev)
      && (arr === null || dep === null || dep >= arr), trip.numbers + ' 站序或到发时间无效')
    trip.stops.push({code, arr, dep, number:field(r[5])})
    if (!index.has(code)) index.set(code, [])
    index.get(code)!.push({trip, i})
    station.count++
    stops++
  })
  const trips = Array.from(services.values())
  for (const t of trips) {
    const first = t.stops[0], last = t.stops[t.stops.length-1]
    const segments = [...new Set(t.stops.flatMap(s => s.number.split('/')))]
    check(t.stops.length >= 2 && last.dep === null && segments.every(n => n.trim()) && segments.join('/') === t.numbers,
      t.id + ' 站数、终到时间或换号信息有误')
    t.count = t.stops.length
    t.origin = first.code
    t.end = last.code
    t.departure = first.dep!
    t.arrival = last.arr!
  }
  const catalog: Catalog = {
    meta, stations: [...stations.values()], trips: trips.length, stops,
    regions: [...areas].map(([p,c]) => [p, [...c]]),
  }
  const call = (t: Trip, i: number, j: number): Call => ({trip:summary(t), from:t.stops[i], to:t.stops[j], i, j})
  function query(message: Exclude<Message, {type:'open'}>) {
    const {type, input} = message
    switch (type) {
      case 'station': return (index.get(input) ?? []).map(({trip,i}) => call(trip,i,i))
      case 'train': {
        const q = input.trim().toUpperCase()
        return trips.filter(t => t.numbers.toUpperCase() === q || t.numbers.toUpperCase().split('/').includes(q)).map(summary)
      }
      case 'detail': {
        const trip = services.get(input)
        check(trip, '本包没有这趟车')
        return trip
      }
      case 'direct': {
        const to = new Set(input.to), results: Call[] = []
        for (const code of input.from) for (const {trip,i} of index.get(code) ?? []) {
          for (let j=i+1; j<trip.count; j++) if (to.has(trip.stops[j].code)) results.push(call(trip,i,j))
        }
        return results
      }
      case 'rankings': return trips.map(t => ({
        ...summary(t), areas:[...new Set(t.stops.map(s => {
          const a = stations.get(s.code)!
          return a.province + '/' + a.city
        }))].join('、'),
      }))
    }
  }
  return {catalog, query}
}
