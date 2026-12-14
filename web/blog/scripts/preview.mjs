// Serves the generated blog (.output/public) the way Azure Static Web Apps will (staticwebapp.config.json): global
// headers with the CSP, 301 redirects of old slugs, folder index pages without a trailing slash, 404.html with 404.
// For checking the build in a browser (CSP violations in the console, screenshots, Lighthouse); not for production.
//   npm run preview [-- --port 4173]
import { createReadStream, existsSync, readFileSync, statSync } from 'node:fs'
import { createServer } from 'node:http'
import { extname, join, normalize, sep } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { createBrotliCompress, createGzip } from 'node:zlib'

const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json',
  '.xml': 'application/xml',
  '.txt': 'text/plain; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff',
  '.webp': 'image/webp',
  '.ico': 'image/x-icon',
}

const COMPRESSIBLE = /^\.(html|js|css|json|xml|txt|svg)$/

const publicDir = fileURLToPath(new URL('../.output/public', import.meta.url))
const { port } = parseArgs({ options: { port: { type: 'string', default: '4173' } } }).values
/** Read on every request: a new build changes the CSP hashes and redirects without restarting the server. */
function readConfig() {
  const config = JSON.parse(readFileSync(join(publicDir, 'staticwebapp.config.json'), 'utf8'))
  // Served over http on localhost: upgrading requests to https would break every asset; the rest of the CSP stays.
  config.globalHeaders['Content-Security-Policy'] = config.globalHeaders[
    'Content-Security-Policy'
  ].replace(/;\s*upgrade-insecure-requests/, '')
  return config
}

/** SWA route patterns: exact paths and a trailing `*`. */
const matches = (pattern, path) =>
  pattern.endsWith('*') ? path.startsWith(pattern.slice(0, -1)) : pattern === path

function fileFor(path) {
  const target = normalize(join(publicDir, decodeURIComponent(path)))
  if (target !== publicDir && !target.startsWith(publicDir + sep)) return null
  if (existsSync(target) && statSync(target).isFile()) return target
  const index = join(target, 'index.html')
  return existsSync(index) ? index : null
}

createServer((request, response) => {
  const config = readConfig()
  const url = new URL(request.url ?? '/', 'http://localhost')
  let path = url.pathname
  const headers = { ...config.globalHeaders }

  if (path.length > 1 && path.endsWith('/')) {
    response.writeHead(301, { ...headers, Location: path.slice(0, -1) + url.search }).end()
    return
  }
  for (const route of config.routes) {
    if (!matches(route.route, path)) continue
    if (route.redirect) {
      response.writeHead(route.statusCode ?? 302, { ...headers, Location: route.redirect }).end()
      return
    }
    Object.assign(headers, route.headers)
    break
  }

  let status = 200
  let file = fileFor(path)
  if (!file) {
    status = 404
    file = join(publicDir, config.responseOverrides['404'].rewrite)
  }
  headers['Content-Type'] = TYPES[extname(file)] ?? 'application/octet-stream'
  // Compressed like Static Web Apps (brotli, else gzip), so Lighthouse sees the sizes production sends.
  const accepts = String(request.headers['accept-encoding'] ?? '')
  const encoding = !COMPRESSIBLE.test(extname(file))
    ? null
    : accepts.includes('br')
      ? 'br'
      : accepts.includes('gzip')
        ? 'gzip'
        : null
  if (!encoding) {
    response.writeHead(status, headers)
    createReadStream(file).pipe(response)
    return
  }
  response.writeHead(status, { ...headers, 'Content-Encoding': encoding, Vary: 'Accept-Encoding' })
  createReadStream(file)
    .pipe(encoding === 'br' ? createBrotliCompress() : createGzip())
    .pipe(response)
}).listen(Number(port), () => {
  process.stdout.write(`Blog preview: http://localhost:${port}\n`)
})
