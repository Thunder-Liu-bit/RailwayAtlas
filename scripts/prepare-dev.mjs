// Development only. Production Pages still uses the selected published release in pages.yml.
import { execFileSync, execSync } from 'node:child_process'
import { existsSync } from 'node:fs'
import { mkdir, readFile, writeFile } from 'node:fs/promises'
import { createHash } from 'node:crypto'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const { values: flags } = parseArgs({ options: { start: { type: 'boolean' }, offline: { type: 'boolean' } } })
const root = fileURLToPath(new URL('../', import.meta.url))
const input = join(root, 'artifacts', 'web-input')
const web = join(root, 'RailwayWeb')
const options = { cwd: web, stdio: 'inherit' }

async function prepare() {
  if (Number(process.versions.node.split('.')[0]) < 24) throw Error('请使用 Node.js 24 或更新版本')
  const project = await readFile(join(root, 'RailwayEditor/RailwayEditor.csproj'), 'utf8')
  const version = project.match(/<Version>(\d+\.\d+\.\d+)<\/Version>/)?.[1]
  const config = await readFile(join(root, 'installer/latest.psd1'), 'utf8')
  const date = config.match(/Date\s*=\s*'(\d{8})'/)?.[1]
  if (!date || !version || date === '20261224') throw Error('无法确定发行版或始发日')
  const url = 'https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v' + version + '/'
  async function get(name, expected) {
    const path = join(input, name)
    const present = existsSync(path)
    let data
    if (present) data = await readFile(path)
    else {
      if (flags.offline) throw Error('离线模式缺少 ' + path)
      console.log('下载', url + name)
      const r = await fetch(url + name, { signal: AbortSignal.timeout(120000) })
      if (!r.ok) throw Error(name + ' 下载失败 HTTP ' + r.status)
      data = Buffer.from(await r.arrayBuffer())
    }
    if (expected && createHash('sha256').update(data).digest('hex') !== expected)
      throw Error(name + ' 校验失败，检查同版文件及校验表。已有文件不会被覆盖')
    return { data, path, present }
  }

  const manifest = await get('SHA256SUMS.txt')
  const files = [manifest]
  const lines = manifest.data.toString('utf8').trim().split(/\r?\n/).map(s => s.trim().split(/\s+/))
  for (const d of [date, '20261224']) {
    const name = 'RailwayData-' + d + '.db'
    const matches = lines.filter(([, file]) => file === name)
    if (matches.length !== 1 || !/^[a-f0-9]{64}$/i.test(matches[0][0]))
      throw Error('校验表与配置不匹配，请检查 ' + name)
    files.push(await get(name, matches[0][0].toLowerCase()))
  }
  await mkdir(input, { recursive: true })
  for (const f of files) if (!f.present) await writeFile(f.path, f.data, { flag: 'wx' })

  if (!existsSync(join(web, 'node_modules'))) {
    if (flags.offline) throw Error('请先联网安装 RailwayWeb 依赖')
    execSync('npm ci --ignore-scripts --no-audit --no-fund', options)
  }
  execFileSync(process.execPath, ['scripts/data.mjs', input], options)
  if (flags.start) execSync('npm run dev -- --host 127.0.0.1 --port 5173 --strictPort', options)
}

prepare().catch(error => {
  console.error(error.message)
  console.error('手动准备方法见 docs/DEVELOPMENT.md')
  process.exitCode = 1
})
