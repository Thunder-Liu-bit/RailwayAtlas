import { chromium } from 'playwright'
import { createServer } from 'node:http'
import { readFile, mkdir } from 'node:fs/promises'
import { extname, resolve, sep } from 'node:path'
import assert from 'node:assert/strict'
import { sample } from './fixture.mjs'

const base = '/RailwayAtlas/'
const mime = {'.wasm':'application/wasm','.css':'text/css','.html':'text/html','.js':'text/javascript',
  '.json':'application/json','.webmanifest':'application/manifest+json','.png':'image/png','.svg':'image/svg+xml','.txt':'text/plain'}
const downloads = []
let damaged = false
let disconnected = false
const server = createServer(async (req,res) => {
  if (disconnected) return res.writeHead(503).end()
  const url = new URL(req.url,'http://localhost')
  const path = resolve('dist',url.pathname.slice(base.length) || 'index.html')
  if (!url.pathname.startsWith(base) || !path.startsWith(resolve('dist')+sep)) return res.writeHead(404).end()
  try {
    const body = await readFile(path)
    if (extname(path)==='.db') {
      downloads.push(url.pathname)
      if (damaged) body[0] ^= 1
    }
    res.writeHead(200,{'Content-Type':mime[extname(path)] ?? 'application/octet-stream','Cache-Control':'no-cache'})
    res.end(body)
  } catch {res.writeHead(404).end()}
})
await new Promise(done => server.listen(0,'127.0.0.1',done))
const site = 'http://127.0.0.1:'+server.address().port+base
const issues = []
let browser, page
const out = 'test-results/'
await mkdir(out,{recursive:true})
async function shot(name) {
  await page.screenshot({path:out+name+'.png',fullPage:true})
  assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' 有横向溢出')
}
try {
  browser = await chromium.launch({channel:process.env.BROWSER_CHANNEL || 'msedge',headless:true})
  const ctx = await browser.newContext({viewport:{width:390,height:844},isMobile:true,hasTouch:true,locale:'zh-CN'})
  page = await ctx.newPage()
  page.setDefaultTimeout(15000)
  page.on('pageerror',e=>{issues.push(e.message);console.log(e.message)})
  page.on('console',m=>{if (m.type()==='error') console.log('browser:',m.text())})
  const button = name=>page.getByRole('button',{name,exact:true})
  const text = s=>page.getByText(s,{exact:true}).filter({visible:true}).first()
  const field = name=>page.getByRole('textbox',{name,exact:true})
  const go = async name => page.locator('nav').getByText(name,{exact:true}).tap()
  const back = async () => button('返回').tap()
  await page.goto(site)
  await button('下载并启用').waitFor()
  await page.evaluate(()=>navigator.serviceWorker.ready.then(()=>true))
  await shot('01-choose')
  assert.equal(await page.getByRole('radio').filter({hasText:/数据截止 \d{4}\.\d{2}\.\d{2}/}).count(),2)
  await page.setViewportSize({width:320,height:640})
  await shot('01-small')
  await page.setViewportSize({width:390,height:844})
  assert.equal(downloads.length,0)
  await button('下载并启用').tap()
  await field('车站').waitFor()
  await shot('02-home')
  assert.equal(downloads.length,1)
  await field('车站').fill('白云机场')
  await page.locator('.suggestions button').first().waitFor()
  await shot('02-choices')
  await field('车站').fill('BJP')
  await page.locator('.suggestions button').first().tap()
  await page.locator('.rowtitle').first().waitFor()
  await page.screenshot({path:out+'03-station.png'})
  const countBefore = await page.locator('.tools b').innerText()
  while (await button('加载更多').isVisible()) await button('加载更多').click()
  assert.equal(await page.locator('.call').count(),parseInt(countBefore))
  await page.evaluate(()=>window.scrollTo(0,document.body.scrollHeight))
  const last = await page.locator('.call').last().boundingBox()
  assert(last.y + last.height <= (await page.locator('nav').boundingBox()).y)
  await page.screenshot({path:out+'03-last.png'})
  await page.evaluate(()=>window.scrollTo(0,0))
  await page.getByLabel('终到',{exact:true}).uncheck()
  assert.notEqual(await page.locator('.tools b').innerText(),countBefore)
  await page.getByLabel('终到',{exact:true}).check()
  await button('收藏').tap()
  await page.locator('.rowtitle').first().tap()
  await page.locator('.stop').first().waitFor()
  assert.match(await page.locator('.banner').innerText(),/查询站 北京/)
  assert.equal(await page.locator('.stop.highlight').count(),1)
  await page.screenshot({path:out+'04-trip.png'})
  await back()
  await back()
  await go('探索')
  await text('省市查车站').tap()
  await button('四川').tap()
  await button('甘孜藏族自治州').tap()
  await page.getByText(/共 0 座车站/).waitFor()
  await go('探索')
  await text('全车次排行榜').tap()
  await page.locator('.rank').first().waitFor()
  await page.getByLabel('排行方式').selectOption({label:'全程历时'})
  await button('切换升降序').tap()
  await page.screenshot({path:out+'05-rank.png'})
  await go('管理')
  await page.getByRole('radio').last().tap()
  damaged = true
  await button('下载独立副本').tap()
  await page.getByText(/下载文件校验不符/).waitFor()
  assert.equal(await page.locator('.installed').count(),1)
  damaged = false
  await button('下载独立副本').tap()
  await button('启用').waitFor()
  assert.equal(await page.locator('.installed').count(),2)
  await button('启用').tap()
  await field('车站').waitFor()
  assert.match(await page.locator('.edition').innerText(),/2026\.12\.24/)
  await ctx.setOffline(true)
  disconnected = true
  await page.reload()
  await field('车站').waitFor()
  assert.match(await page.locator('.edition').innerText(),/2026\.12\.24/)
  await text('离线可用').waitFor()
  await go('车次')
  await field('车次').fill('G1')
  await button('查询').tap()
  await page.locator('.stop').first().waitFor()
  await go('管理')
  const file = page.locator('input[type=file]')
  await file.setInputFiles({name:'bad.db',mimeType:'application/octet-stream',buffer:Buffer.from('bad file')})
  await page.getByRole('alert').waitFor()
  assert.equal(await page.locator('.installed').count(),2)
  const example = await sample()
  await file.setInputFiles({name:'sample.db',mimeType:'application/octet-stream',buffer:Buffer.from(example.export())})
  example.close()
  await text('海湾夜行线').waitFor()
  await page.locator('.installed').filter({hasText:'海湾夜行线'}).getByText('启用',{exact:true}).tap()
  await field('车站').fill('石桥')
  assert.equal(await page.locator('.suggestions button').count(),2)
  await go('站站')
  for (const [title,code] of [['上车站','NQA'],['下车站','BQA']]) {
    await field(title).fill(code)
    await page.locator('.suggestions button').first().tap()
  }
  await button('查询直达列车').tap()
  await text('29分').waitFor()
  assert.equal(await page.locator('.call').count(),2)
  await page.getByLabel('严格指定两站').check()
  await text('1 条直达区间').waitFor()
  await page.locator('.filters summary').tap()
  await page.getByLabel('上车角色').selectOption({label:'始发'})
  await text('0 条直达区间').waitFor()
  await page.getByLabel('上车角色').selectOption({label:'经过'})
  await text('1 条直达区间').waitFor()
  await page.locator('.filters summary').tap()
  await shot('06-direct')
  await page.locator('.rowtitle').first().tap()
  await text('换号为 N7').waitFor()
  assert.match(await page.locator('.banner').innerText(),/所选区间.*29分/)
  assert.equal(await page.locator('.stop.highlight').count(),2)
  await shot('07-night')
  await go('车次')
  await field('车次').fill('n7')
  await button('查询').tap()
  await text('换号为 N7').waitFor()
  assert.equal(await page.locator('.banner:visible').count(),0)
  await page.reload()
  await field('车站').waitFor()
  await page.setViewportSize({width:320,height:640})
  await shot('08-small')
  await page.setViewportSize({width:860,height:980})
  await shot('09-tablet')
  await ctx.close()
  disconnected = false
  const clean = await browser.newContext({viewport:{width:360,height:780},isMobile:true,hasTouch:true,locale:'zh-CN',colorScheme:'dark'})
  page = await clean.newPage()
  page.setDefaultTimeout(15000)
  page.on('pageerror',e=>issues.push(e.message))
  await page.goto(site)
  await button('下载并启用').waitFor()
  await page.evaluate(()=>navigator.serviceWorker.ready.then(()=>true))
  await shot('10-dark')
  const n = downloads.length
  disconnected = true
  await clean.setOffline(true)
  await page.reload()
  await button('下载并启用').waitFor()
  const local = await sample()
  await page.locator('input[type=file]').setInputFiles({name:'用户自制.db',mimeType:'application/octet-stream',buffer:Buffer.from(local.export())})
  local.close()
  await field('车站').waitFor()
  assert.equal(downloads.length,n)
  await field('车站').fill('shiqiao')
  await page.locator('.suggestions button').nth(1).tap()
  await text('V8/N7').waitFor()
  await shot('11-dark-station')
  assert.deepEqual(issues,[])
  console.log('OK: Pages 子路径、手动下载、摘要错误拦截、断网重启、两份正式库、示例导入、跨日和换号')
} catch(e) {
  if (page) {
    console.log((await page.locator('body').innerText()).slice(0,650))
    await page.screenshot({path:out+'failure.png'})
  }
  throw e
} finally {
  await browser?.close()
  server.close()
}
