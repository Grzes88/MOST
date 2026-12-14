// Build settings of the blog from environment variables (never from files in the repository):
//   MOST_DELIVERY_URL   API address, e.g. https://api.goodpages.eu
//   WORKSPACE_SLUG      the workspace whose blog is built, e.g. rondelek
//   MOST_BUILD_KEY      build key, sent only as the X-Most-Build-Key header (optional; without it the normal limit)
//   MOST_MEDIA_ORIGIN   origin of the MOST images, e.g. https://stmedia….blob.core.windows.net (CSP img-src)
//   MOST_BLOG_FIXTURE_DIR  build from JSON files instead of the API (CI, screenshots): scripts/with-fixture.mjs
// Read at the moment of use, so nothing of it is copied into the runtime config or the generated files.
import { createDeliveryClient, httpTransport, type DeliveryClient } from './client'
import { fixtureTransport } from './fixture'

let client: DeliveryClient | undefined

function required(name: string): string {
  const value = process.env[name]?.trim()
  if (!value) {
    throw new Error(`The blog build needs the environment variable ${name}.`)
  }
  return value
}

/** One client per process (its cache spans the whole build). */
export function deliveryFromEnv(): DeliveryClient {
  if (client) return client
  const fixtureDir = process.env.MOST_BLOG_FIXTURE_DIR?.trim()
  const transport = fixtureDir
    ? fixtureTransport(fixtureDir)
    : httpTransport(required('MOST_DELIVERY_URL'), required('WORKSPACE_SLUG'))
  client = createDeliveryClient({ transport, buildKey: process.env.MOST_BUILD_KEY?.trim() })
  return client
}

/** Origin of the images (CSP img-src); every image address of the data must start with it. */
export function mediaOriginFromEnv(): string {
  const origin = new URL(required('MOST_MEDIA_ORIGIN')).origin
  if (!origin.startsWith('https://')) {
    throw new Error('MOST_MEDIA_ORIGIN must be an https origin.')
  }
  return origin
}
