import type { RequestName, Requests, Metadata } from './domain.ts'
export interface Remote {
  date: string
  cutoff: string
  version: string
  path: string
  sha256: string
  size: number
  trips: number
  stations: number
  stops: number
}
export interface Pack {
  id: string
  source: 'official' | 'import'
  filename: string
  size: number
  sha256: string
  meta: Metadata
  trips: number
  stations: number
}
export async function digest(data: ArrayBuffer) {
  const hash = await crypto.subtle.digest('SHA-256', data)
  return Array.from(new Uint8Array(hash), b => b.toString(16).padStart(2,'0')).join('')
}
export async function catalog(refresh = false): Promise<Remote[]> {
  const r = await fetch('./catalog.json', {cache:refresh ? 'no-store' : 'default'})
  if (!r.ok) throw new Error('运行图目录暂不可用')
  const list: Remote[] = await r.json()
  if (list.length !== 2 || !list.some(p=>p.date==='20261224') ||
    !list.every(p=>/^\d{8}$/.test(p.date) && /^\d{8}$/.test(p.cutoff) && p.path === 'packs/RailwayData-' + p.date + '.db' && /^[a-f0-9]{64}$/.test(p.sha256)))
    throw new Error('运行图目录格式错误')
  return list
}
export async function download(pack: Remote) {
  const res = await fetch('./' + pack.path + '?v=' + pack.sha256, {cache:'no-store'})
  if (!res.ok) throw new Error('下载失败，请检查网络后重试')
  const data = await res.arrayBuffer()
  if (data.byteLength !== pack.size || await digest(data) !== pack.sha256)
    throw new Error('下载文件校验不符，请刷新目录后重试')
  return data
}

const storeName = 'library'
let library: Promise<IDBDatabase> | undefined
async function store() {
  if (!library) library = new Promise((resolve,reject) => {
    const req = indexedDB.open('RailwayAtlas:' + new URL('.',document.baseURI).pathname,1)
    req.onupgradeneeded = () => req.result.createObjectStore(storeName)
    req.onsuccess = () => resolve(req.result)
    req.onerror = () => reject(req.error)
  })
  return library
}
export async function get<T>(key: string): Promise<T | undefined> {
  const db = await store()
  return new Promise((resolve,reject) => {
    const req = db.transaction(storeName).objectStore(storeName).get(key)
    req.onsuccess = () => resolve(req.result)
    req.onerror = () => reject(req.error)
  })
}
export async function listPacks(): Promise<Pack[]> {
  const db = await store()
  return new Promise((resolve,reject) => {
    const req = db.transaction(storeName).objectStore(storeName).getAll(IDBKeyRange.bound('info:','info;'))
    req.onsuccess = () => resolve(req.result)
    req.onerror = () => reject(req.error)
  })
}
export async function save(entries: [string,unknown][]) {
  const db = await store()
  return new Promise<void>((resolve,reject) => {
    const tx = db.transaction(storeName,'readwrite')
    tx.oncomplete = () => resolve()
    tx.onabort = () => reject(tx.error)
    for (const [key,value] of entries) tx.objectStore(storeName).put(value,key)
  })
}

// Build each candidate in isolation. Keep the previous worker until validation and persistence succeed.
export class Rail {
  private worker = new Worker(new URL('./rail.worker.ts', import.meta.url), {type:'module'})
  private key = 0
  private responses = new Map<number,{resolve:(value:any)=>void,reject:(reason:Error)=>void}>()
  constructor() {
    this.worker.onmessage = ({ data: {key, error, result} }) => {
      const pending = this.responses.get(key)
      this.responses.delete(key)
      if (error) pending?.reject(new Error(error))
      else pending?.resolve(result)
    }
    this.worker.onerror = () => this.close()
  }
  close() {
    this.worker.terminate()
    for (const task of this.responses.values()) task.reject(new Error('查询进程已结束，请重新打开运行图'))
    this.responses.clear()
  }
  ask<K extends RequestName>(type: K, input: Requests[K][0]): Promise<Requests[K][1]> {
    const key = ++this.key
    return new Promise((resolve,reject) => {
      this.responses.set(key,{resolve,reject})
      this.worker.postMessage({key,type,input})
    })
  }
}
