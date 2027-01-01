import { readFile } from 'node:fs/promises'
import initSqlJs from 'sql.js'

export const sql = await initSqlJs()
export async function sample() {
  const db = new sql.Database()
  db.run(`
    PRAGMA user_version=1;
    CREATE TABLE meta(title TEXT);
    INSERT INTO meta VALUES('海湾夜行线');
    CREATE TABLE station(code TEXT PRIMARY KEY,name TEXT,py TEXT,short TEXT,province TEXT,city TEXT);
    CREATE TABLE admin_city(province TEXT,city TEXT,PRIMARY KEY(province,city));
    CREATE TABLE trip(id TEXT PRIMARY KEY,numbers TEXT,kind TEXT);
    CREATE TABLE stop(id TEXT REFERENCES trip,seq INTEGER,code TEXT REFERENCES station,arr INTEGER,dep INTEGER,number TEXT,PRIMARY KEY(id,seq));
    INSERT INTO trip VALUES('night-01','V8/N7','V');
    INSERT INTO admin_city VALUES('北岸','群岛市');
  `)
  // The bundled tutorial uses plain fields in these two tables.
  async function table(file) {
    return (await readFile('../RailwayEditor/CSV示例/'+file+'.csv','utf8')).trim().split(/\r?\n/).slice(1).map(line=>line.split(','))
  }
  for (const row of await table('stations')) {
    db.run('insert or ignore into admin_city values(?,?)',row.slice(4))
    db.run('insert into station values(?,?,?,?,?,?)',row)
  }
  const m = (day,t) => !t ? null : (Number(day)-1)*1440+Number(t.slice(0,2))*60+Number(t.slice(3))
  for (const [id,seq,num,code,ad,at,dd,dt] of await table('stops'))
    db.run('insert into stop values(?,?,?,?,?,?)',[id,Number(seq)-1,code,m(ad,at),m(dd,dt),num])
  return db
}
