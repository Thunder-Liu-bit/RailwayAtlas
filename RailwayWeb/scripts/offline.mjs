import { createHash } from 'node:crypto'
import { readFile, writeFile, readdir, mkdir, copyFile } from 'node:fs/promises'
import { join } from 'node:path'

const root = 'dist'
const list = JSON.parse(await readFile('public/catalog.json','utf8'))
if (list.length !== 2) throw new Error('请先执行 npm run prepare-data')
await mkdir('dist/packs',{recursive:true})
for (const file of ['catalog.json','mark.svg','app-192.png','app-512.png','apple.png','app.webmanifest']) {
  await copyFile(join('public',file),join(root,file))
}
for (const {path} of list) {
  if (!/^packs\/RailwayData-\d{8}\.db$/.test(path)) throw new Error('运行图文件名异常')
  await copyFile(join('public',path),join(root,path))
}
const hash = createHash('sha256')
const assets = []
await mkdir('dist/notices',{recursive:true})
await copyFile('../THIRD_PARTY_NOTICES.md','dist/notices/data.txt')
const licenses = []
for (const [name,dir] of [['RailwayAtlas','..'], ['Vue','node_modules/vue'], ['Lucide','node_modules/@lucide/vue'], ['sql.js','node_modules/sql.js']]) {
  licenses.push(name + '\n' + await readFile(join(dir, 'LICENSE'),'utf8'))
}
await writeFile('dist/notices/licenses.txt',licenses.join('\n\n'))
const files = (await readdir(root,{recursive:true,withFileTypes:true})).filter(f => f.isFile())
for (const f of files) {
  const path = join(f.parentPath,f.name).replaceAll('\\','/').slice(root.length+1)
  if (path.startsWith('packs/') || path.endsWith('.db')) {
    if (!list.some(p => p.path === path)) throw new Error('发现清单外的数据包，请使用干净的构建目录 ' + path)
  } else assets.push(path)
}
for (const pack of list) {
  const data = await readFile(join(root,pack.path))
  if (createHash('sha256').update(data).digest('hex') !== pack.sha256) throw new Error('分发文件校验失败')
}
for (const path of assets.sort()) hash.update(path).update(await readFile(join(root,path)))
const sw = await readFile('scripts/sw.js','utf8')
const rev = hash.update(sw).digest('hex').slice(0,16)
await writeFile('dist/sw.js',sw.replace('__ASSETS__',JSON.stringify(assets)).replace('__VERSION__',rev))
console.log('离线资源', assets.length, rev)
