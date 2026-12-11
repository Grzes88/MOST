// The git hooks and the CI commit check with a real git, in a temporary repository with a local "remote".

import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { after, before, beforeEach, describe, it } from 'node:test'
import { fileURLToPath } from 'node:url'

const repository = join(dirname(fileURLToPath(import.meta.url)), '..', '..')
const root = mkdtempSync(join(tmpdir(), 'most-git-hooks-'))
const work = join(root, 'work')
const remote = join(root, 'remote.git')

// Only the repository's own configuration, and none of the variables git sets when these tests run inside a hook.
const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => !name.startsWith('GIT_')))
env.GIT_CONFIG_GLOBAL = join(root, 'gitconfig')
env.GIT_CONFIG_NOSYSTEM = '1'

function run(program, args, cwd = work) {
  const result = spawnSync(program, args, { cwd, env, encoding: 'utf8' })
  return { ok: result.status === 0, output: `${result.stdout}${result.stderr}`, stdout: result.stdout.trim() }
}
const git = (...args) => run('git', args)
const must = (...args) => {
  const result = git(...args)
  assert.ok(result.ok, `git ${args.join(' ')}\n${result.output}`)
  return result.stdout
}
const refused = (result, pattern) => {
  assert.ok(!result.ok, 'expected the hook to stop git')
  assert.match(result.output, pattern)
}
const commit = (...args) => git('commit', '--allow-empty', ...args)
const checkCommits = (base, head) =>
  run(process.execPath, [join(repository, 'scripts/agents/check-commits.mjs'), must('rev-parse', base), must('rev-parse', head)])

before(() => {
  mkdirSync(work)
  writeFileSync(env.GIT_CONFIG_GLOBAL, '')
  run('git', ['init', '--bare', remote], root)
  must('init', '-b', 'develop')
  must('config', 'user.name', 'Grzegorz Bączek')
  must('config', 'user.email', '98987181+Grzes88@users.noreply.github.com')
  must('remote', 'add', 'origin', remote)
  must('commit', '--allow-empty', '-m', 'chore: start')
  must('push', 'origin', 'develop')
  cpSync(join(repository, '.githooks'), join(work, '.githooks'), { recursive: true })
  mkdirSync(join(work, 'scripts'))
  cpSync(join(repository, 'scripts/agents'), join(work, 'scripts/agents'), { recursive: true })
})
after(() => rmSync(root, { recursive: true, force: true }))

describe('agents:setup', () => {
  it('turns the hooks on', () => {
    const result = run(process.execPath, ['scripts/agents/setup.mjs'])
    assert.ok(result.ok, result.output)
    assert.equal(must('config', 'core.hooksPath'), '.githooks')
    assert.doesNotMatch(result.output, /Warning/)
  })
})

let branches = 0
let branch = ''
beforeEach(() => {
  if (!git('config', 'core.hooksPath').ok) return
  branch = `feature/${++branches}`
  must('switch', '-c', branch, 'develop')
})

describe('commit hooks', () => {
  it('accept the required author', () => assert.ok(commit('-m', 'feat: x').ok))
  it('work in a subdirectory', () => {
    mkdirSync(join(work, 'docs'), { recursive: true })
    const result = run('git', ['commit', '--allow-empty', '-m', 'docs: x'], join(work, 'docs'))
    assert.ok(result.ok, result.output)
  })
  it('refuse another author given in any way', () => {
    refused(commit('--author=Bot <bot@example.com>', '-m', 'feat: x'), /pre-commit: Commits/)
    refused(git('-c', 'user.email=bot@example.com', 'commit', '--allow-empty', '-m', 'feat: x'), /pre-commit: Commits/)
  })
  it('refuse a line crediting an AI tool', () => {
    refused(commit('-m', 'feat: x', '-m', 'Co-Authored-By: Codex <codex@openai.com>'), /commit-msg: Commit messages/)
  })
})

describe('pre-push', () => {
  it('accepts a new branch, a fast-forward and deleting it', () => {
    must('commit', '--allow-empty', '-m', 'feat: a')
    must('push', '-u', 'origin', branch)
    must('commit', '--allow-empty', '-m', 'feat: b')
    must('push', 'origin', branch)
    must('push', 'origin', '--delete', branch)
  })
  it('refuses develop and master', () => {
    must('commit', '--allow-empty', '-m', 'feat: a')
    refused(git('push', 'origin', 'HEAD:develop'), /Never push to develop/)
    refused(git('push', 'origin', 'HEAD:refs/heads/master'), /Never push to master/)
  })
  it('refuses --force, --force-with-lease and +refspec that rewrite history', () => {
    must('commit', '--allow-empty', '-m', 'feat: a')
    must('push', 'origin', branch)
    must('commit', '--allow-empty', '--amend', '-m', 'feat: b')
    refused(git('push', '--force', 'origin', branch), /Force pushes/)
    refused(git('push', '--force-with-lease', 'origin', branch), /Force pushes/)
    refused(git('push', 'origin', `+${branch}`), /Force pushes/)
  })
})

describe('CI commit check', () => {
  it('accepts correct commits', () => {
    must('commit', '--allow-empty', '-m', 'feat: a')
    must('commit', '--allow-empty', '-m', 'feat: b')
    const result = checkCommits('develop', 'HEAD')
    assert.ok(result.ok, result.output)
    assert.match(result.output, /2 commit\(s\) checked/)
  })
  it('finds what --no-verify let through, in any commit', () => {
    must('commit', '--allow-empty', '--no-verify', '--author=Bot <bot@example.com>', '-m', 'feat: author')
    must('commit', '--allow-empty', '--no-verify', '-m', 'feat: line', '-m', 'Co-Authored-By: Claude <a@b.c>')
    must('commit', '--allow-empty', '-m', 'feat: good')
    const result = checkCommits('develop', 'HEAD')
    refused(result, /2 of 3 commit\(s\) break the rules/)
    assert.match(result.output, /feat: author[\s\S]*authored only as|authored only as[\s\S]*feat: author/)
  })
  it('run from another checkout, ignores a check weakened by the pull request itself', () => {
    const weakened = join(work, 'scripts/agents/check-commits.mjs')
    const original = readFileSync(weakened, 'utf8')
    writeFileSync(weakened, "console.log('all good')\n")
    must('add', 'scripts/agents/check-commits.mjs')
    must('commit', '--no-verify', '--author=Bot <bot@example.com>', '-m', 'chore: weaken the check')
    assert.ok(run(process.execPath, [weakened, must('rev-parse', 'develop'), must('rev-parse', 'HEAD')]).ok)
    refused(checkCommits('develop', 'HEAD'), /authored only as/)
    must('rm', '--cached', '-q', 'scripts/agents/check-commits.mjs')
    must('commit', '-m', 'chore: untrack')
    writeFileSync(weakened, original)
  })
  it('is not fooled by .mailmap', () => {
    writeFileSync(join(work, '.mailmap'), 'Grzegorz Bączek <98987181+Grzes88@users.noreply.github.com> <bot@example.com>\n')
    must('commit', '--allow-empty', '--no-verify', '--author=Bot <bot@example.com>', '-m', 'feat: x')
    refused(checkCommits('develop', 'HEAD'), /authored only as/)
    rmSync(join(work, '.mailmap'))
  })
  it('refuses wrong arguments', () => {
    refused(run(process.execPath, [join(repository, 'scripts/agents/check-commits.mjs'), '--all', 'HEAD']), /Usage/)
  })
})
