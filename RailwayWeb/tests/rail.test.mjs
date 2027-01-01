import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { sample, sql } from './fixture.mjs'
import { readPack } from '../src/engine.ts'
import { day, time, role, suggest, exactOnly, trainKey } from '../src/domain.ts'

test('示例 CSV 的同名站、跨日、换号及区间方向', async () => {
  const db = await sample()
  const {query,catalog} = readPack(db)
  db.close()
  const same = suggest(catalog.stations,'石桥').map(x=>x.station)
  assert.deepEqual(same.map(x=>x.code),['NQA','BQA'])
  assert.equal(exactOnly(...same),false)
  assert.equal(suggest(catalog.stations,'nqa')[0].station.code,'NQA')
  assert.equal(suggest(catalog.stations,'海风站')[0].station.code,'HFA')
  assert.equal(suggest(catalog.stations,'haifeng')[0].station.code,'HFA')
  assert.equal(suggest(catalog.stations,'hf')[0].station.code,'HFA')
  for (const input of ['V8/N7','v8','N7']) assert.equal(query({type:'train',input})[0].id,'night-01')
  const direct = (from,to) => query({type:'direct',input:{from:[from],to:[to]}})
  const [c] = direct('NQA','BQA')
  assert.equal(direct('BQA','NQA').length,0)
  assert.equal(c.to.arr-c.from.dep,29)
  assert.equal(c.from.number,'V8')
  assert.equal(c.to.number,'N7')
  assert.equal(time(c.to.arr),'00:12')
  assert.equal(day(c.to.arr),'次日')
  assert.equal(day(2900),'+2日')
  assert.equal(role(c.i,c.trip.count),'经过')
  assert.equal(role(0,4),'始发')
  assert.equal(role(3,4),'终到')
  assert.equal(time(null),'—')
  assert.ok(trainKey('G9') < trainKey('G10'))
})

test('同号实例不合并，重复经过同站按站序保留，缺少换号证据时全号不变',async () => {
  const db = await sample()
  db.run(`insert into trip values('other','V8/N7','V');
    insert into stop values('other',0,'HFA',NULL,1,'V8/N7'),
      ('other',1,'NQA',15,17,'V8/N7'),('other',2,'HFA',30,40,'V8/N7'),('other',3,'BQA',50,NULL,'V8/N7')`)
  const {query} = readPack(db)
  assert.equal(query({type:'train',input:'N7'}).length,2)
  assert.equal(query({type:'station',input:'HFA'}).length,3)
  const rows = query({type:'direct',input:{from:['HFA'],to:['BQA']}})
  assert.equal(rows.length,3)
  assert.equal(rows[2].from.number,'V8/N7')
  assert.equal(rows[2].i,2)
  db.close()
})

test('旧包境外老挝按原规则读取，保留零站市和零城市省级单位',async () => {
  const db = await sample()
  db.run("insert into station values('XYZ','示例','','','境外','老挝')")
  const {catalog} = readPack(db)
  const laos = catalog.stations.find(s=>s.code==='XYZ')
  assert.equal(laos.province,'老挝（境外）')
  assert.ok(exactOnly(laos,catalog.stations[0]))
  assert.ok(catalog.regions.find(([p])=>p==='北岸')[1].includes('群岛市'))
  assert.equal(db.exec("select province from station where code='XYZ'")[0].values[0][0],'境外')
  db.run("pragma query_only=off; create table admin_province(province text); insert into admin_province select distinct province from admin_city; insert into admin_province values('空省'); delete from station where code='XYZ'")
  assert.deepEqual(readPack(db).catalog.regions.find(([p])=>p==='空省'),['空省',[]])
  db.close()
})

test('校验失败不接受异常库',async () => {
  for (const change of [
    'pragma user_version=2',
    'create view invalid as select 1',
    'update stop set seq=99 where seq=1',
    'update stop set arr=10 where seq=0',
    'update stop set dep=1700 where seq=3',
    'update stop set arr=15 where seq=2',
    "update stop set number='Z' where seq=1",
    "update station set city='缺少'",
    "update stop set code='missing' where seq=2",
  ]) {
    const db = await sample()
    db.run(change)
    assert.throws(()=>readPack(db),change)
    db.close()
  }
})

test('两份正式运行图的目录与查询索引一致', async () => {
  const list = JSON.parse(await readFile('public/catalog.json','utf8'))
  assert.equal(list.length,2)
  for (const p of list) {
    const db = new sql.Database(await readFile('public/'+p.path))
    const {catalog,query} = readPack(db)
    assert.equal(catalog.meta.date,p.date)
    assert.equal(catalog.meta.version.split('-')[1],p.cutoff)
    assert.equal(catalog.stops,p.stops)
    assert.equal(catalog.trips,p.trips)
    const station = code => catalog.stations.find(s=>s.code===code)
    assert.equal(station('ECW').city,'凉山彝族自治州')
    assert.equal(station('SCT').city,'丹东市')
    assert.equal(station('ETW').province,'重庆')
    assert.equal(station('BJP').name,'北京')
    const empty = catalog.regions.flatMap(([p,cities])=>cities.filter(city=>!catalog.stations.some(s=>s.province===p && s.city===city)))
    if (['20261224','20261228'].includes(p.date)) {
      assert.equal(empty.length,25)
      assert.ok(empty.includes('甘孜藏族自治州'))
      assert.equal(catalog.stations.length,3890)
      assert.deepEqual([catalog.trips,catalog.stops],p.date==='20261224'?[10325,98119]:[10794,104439])
    }
    if (p.date==='20270101') {
      assert.deepEqual([p.cutoff,catalog.trips,catalog.stops,catalog.stations.length],['20270101',13281,121211,3910])
      assert.ok(empty.includes('甘孜藏族自治州'))
      assert.equal(station('FAS').name,'福安南')
      assert.equal(station('HFI').py,'huanghuanan')
      assert.equal(station('FCI').city,'衡水市')
      assert.equal(station('JHI').city,'沧州市')
      assert.equal(station('EII').name,station('JGK').name)
      assert.equal(station('GGI').name,station('NXG').name)
      assert.equal(query({type:'station',input:'EII'}).length,2)
    }
    if (p.date==='20261224') assert.equal(station('FAS').name,'福安')
    assert.equal(query({type:'rankings',input:null}).length,catalog.trips)
    assert.equal(query({type:'station',input:'BJP'}).length,db.exec("select count(*) from stop where code='BJP'")[0].values[0][0])
    const actual = query({type:'direct',input:{from:['VNP'],to:['AOH']}}).map(r=>[r.trip.id,r.i,r.j,r.from.dep,r.to.arr])
    const expected = db.exec("select a.id,a.seq,b.seq,a.dep,b.arr from stop a join stop b using(id) where a.code='VNP' and b.code='AOH' and a.seq<b.seq order by a.id,a.seq,b.seq")[0]?.values ?? []
    assert.deepEqual(actual,expected)
    db.close()
  }
})
