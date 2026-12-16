// Runs a Nuxt command (`generate`, `dev`) on the fixture data (test/fixtures/delivery) instead of the Delivery API:
// no network, fictional domain blog.example. CI and screenshots use it.
//   node scripts/with-fixture.mjs nuxt generate
// MOST_BUILD_KEY from the environment is passed on (CI sets a dummy one to check it never reaches the output).
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const [command, ...args] = process.argv.slice(2)
if (!command) {
  process.stderr.write('Usage: node scripts/with-fixture.mjs <command> [args…]\n')
  process.exit(2)
}

const env = {
  ...process.env,
  MOST_BLOG_FIXTURE_DIR: fileURLToPath(new URL('../test/fixtures/delivery', import.meta.url)),
  MOST_MEDIA_ORIGIN: 'https://media.blog.example',
  WORKSPACE_SLUG: 'fixture',
}
const result = spawnSync(command, args, {
  stdio: 'inherit',
  env,
  shell: process.platform === 'win32',
})
process.exit(result.status ?? 1)
