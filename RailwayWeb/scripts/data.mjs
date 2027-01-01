// Stage only verified, published SQLite files. This never converts GTFS or edits the databases.
import { createHash } from 'node:crypto'
import { mkdir, readFile, writeFile } from 'node:fs/promises'
import { join } from 'node:path'
import initSqlJs from 'sql.js'
import { readPack } from '../src/engine.ts'

const [, , source, localHash] = process.argv
if (!source) throw new Error('请指定已下载的 Release 目录，其中应含 SHA256SUMS.txt 和两份 RailwayData-*.db')
const cfg = await readFile('../installer/latest.psd1', 'utf8')
const date = cfg.match(/Date\s*=\s*'(\d{8})'/)?.[1]
const tag = cfg.match(/Tag\s*=\s*'([^']+)'/)?.[1]
if (!date || !tag || date === '20261224') throw new Error('请检查 installer/latest.psd1')
const fixed = 'ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26'
const sums = new Map()
if (!localHash) {
  const text = await readFile(join(source, 'SHA256SUMS.txt'), 'utf8')
  for (const line of text.trim().split(/\r?\n/)) {
    const [hash, file] = line.trim().split(/\s+/)
    sums.set(file, hash?.toLowerCase())
  }
}
const sql = await initSqlJs()
const catalog = []
for (const d of [date,'20261224']) {
  const file = 'RailwayData-' + d + '.db'
  const bytes = await readFile(join(source, file))
  const sha256 = createHash('sha256').update(bytes).digest('hex')
  const expected = localHash ? (d === date ? localHash.toLowerCase() : fixed) : sums.get(file)
  if (sha256 !== expected || (d === '20261224' && sha256 !== fixed)) throw new Error('校验失败 ' + file)
  const db = new sql.Database(bytes)
  const {meta, stations, trips, stops} = readPack(db).catalog
  db.close()
  const cutoff = meta.version.match(/^GitHub gtfs-(\d{8})-\d{6}$/)?.[1]
  if (!cutoff || (d === date && !meta.description.includes('数据截止 ' + cutoff.replace(/^(....)(..)(..)$/, '$1-$2-$3'))))
    throw new Error('快照版本日不符 ' + file)
  if (meta.date !== d || (d === date && meta.version !== 'GitHub ' + tag) ||
      !meta.description.includes('CC BY 4.0') || !trips || stations.some(s => s.province === '未提供区划'))
    throw new Error('日期、上游版本、署名或区划不符 ' + file)
  const path = 'packs/' + file
  catalog.push({path,sha256,size:bytes.length,date:d,cutoff,trips,stops,stations:stations.length,version:meta.version})
  console.log(file, sha256, trips, stops)
}
await mkdir('public/packs',{recursive:true})
for (const pack of catalog) {
  const bytes = await readFile(join(source, pack.path.slice(6)))
  if (createHash('sha256').update(bytes).digest('hex') !== pack.sha256) throw new Error('运行图已改变')
  await writeFile(join('public',pack.path),bytes)
}
await writeFile('public/catalog.json',JSON.stringify(catalog,null,2))
