import initSqlJs from 'sql.js'
import wasm from 'sql.js/dist/sql-wasm-browser.wasm?url'
import { readPack } from './engine.ts'
import type { Message } from './domain.ts'

let rail: ReturnType<typeof readPack> | undefined
self.onmessage = async ({data}: MessageEvent<Message>) => {
  try {
    let result
    if (data.type === 'open') {
      const sql = await initSqlJs({locateFile: () => wasm})
      const db = new sql.Database(new Uint8Array(data.input))
      try {
        rail = readPack(db)
        result = rail.catalog
      } finally { db.close() }
    } else {
      if (!rail) throw new Error('请先启用运行图')
      result = rail.query(data)
    }
    self.postMessage({key:data.key, result})
  } catch (e) {
    self.postMessage({key:data.key, error:e instanceof Error ? e.message : String(e)})
  }
}
