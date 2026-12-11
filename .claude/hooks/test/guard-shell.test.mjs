// Tests of the PreToolUse guard: npm run agents:test (also run by CI, job "Agent rules").

import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { describe, it } from 'node:test'
import { fileURLToPath } from 'node:url'
import { REQUIRED_AUTHOR } from '../../../.githooks/lib/git-rules.mjs'
import { checkCommand, simpleCommands } from '../guard-shell.mjs'

const GOOD_IDENT = `${REQUIRED_AUTHOR} 1796759760 +0100`

function context({ ident = GOOD_IDENT, branch = 'feature/006b-api-bloga', files = {} } = {}) {
  return {
    cwd: '/repo',
    authorIdent: () => ident,
    currentBranch: () => branch,
    readFile: (path) => {
      const key = Object.keys(files).find((name) => path.replace(/\\/g, '/').endsWith(name))
      if (key === undefined) throw new Error('ENOENT')
      return files[key]
    },
  }
}

const allowed = (command, options) => assert.equal(checkCommand(command, context(options)), null, command)
const blocked = (command, options, fragment) => {
  const reason = checkCommand(command, context(options))
  assert.ok(reason, `expected "${command}" to be blocked`)
  if (fragment) assert.match(reason, fragment)
}

describe('allowed commands', () => {
  const commands = [
    'git status',
    'git diff --stat',
    'git log --oneline -5',
    'git add -A',
    'git switch -c feature/006b-api-bloga',
    'git fetch --prune',
    'git rebase origin/develop',
    'git commit -m "feat(content): add recipe servings scaling"',
    'git commit -am "fix: reject empty recipe title"',
    `git commit -m "$(cat <<'EOF'\nfeat(006b): add site settings\n\nBody text.\nEOF\n)"`,
    'git push -u origin feature/006b-api-bloga',
    'git push origin HEAD',
    'git push',
    'git push origin feature/x:feature/x',
    'gh pr create --base develop --title "feat(006b): x" --body "Opis"',
    'gh pr view 31',
    'gh run view 123',
    'npm run lint',
    'cd web/admin && npm run test',
    'dotnet test',
    'echo "git push --force"',
    'grep -rn "develop" docs',
  ]
  for (const command of commands) {
    it(command.split('\n')[0], () => allowed(command))
  }
})

describe('commit author', () => {
  it('blocks another configured author with a hint how to set it', () => {
    blocked('git commit -m "feat: x"', { ident: 'Claude <noreply@anthropic.com> 1796759760 +0100' }, /git config user\.name/)
  })
  it('blocks --author with another person', () => {
    blocked('git commit --author="Someone <a@b.c>" -m "feat: x"', {}, /authored only as/)
  })
  it('allows --author with the required author', () => {
    allowed(`git commit --author="${REQUIRED_AUTHOR}" -m "feat: x"`)
  })
  it('blocks -c user.email overrides', () => {
    blocked('git -c user.email=bot@example.com commit -m "feat: x"')
  })
  it('blocks GIT_AUTHOR_NAME prefixes', () => {
    blocked('GIT_AUTHOR_NAME=Bot git commit -m "feat: x"')
  })
  it('blocks when the author cannot be determined', () => {
    const ctx = context()
    ctx.authorIdent = () => {
      throw new Error('no git')
    }
    assert.match(checkCommand('git commit -m "feat: x"', ctx) ?? '', /Could not determine/)
  })
  it('does not check the author for other git commands', () => {
    allowed('git status', { ident: 'Claude <noreply@anthropic.com>' })
  })
})

describe('commit message trailers', () => {
  it('blocks Co-Authored-By: Claude in -m', () => {
    blocked('git commit -m "feat: x" -m "Co-Authored-By: Claude <noreply@anthropic.com>"', {}, /Co-Authored-By/)
  })
  it('blocks Co-Authored-By in a heredoc, any case', () => {
    blocked(`git commit -m "$(cat <<'EOF'\nfeat: x\n\nco-authored-by: Claude Opus <noreply@anthropic.com>\nEOF\n)"`)
  })
  it('blocks "Generated with"', () => {
    blocked('git commit -m "feat: x\n\nGenerated with Claude Code"', {}, /Generated with/)
  })
  it('blocks trailers in a message file (-F)', () => {
    blocked('git commit -F msg.txt', { files: { 'msg.txt': 'feat: x\n\nCo-Authored-By: Claude <c@a.i>\n' } })
  })
  it('allows Co-Authored-By of a person', () => {
    allowed('git commit -m "feat: x" -m "Co-Authored-By: Anna <anna@example.com>"')
  })
})

describe('--no-verify', () => {
  for (const command of [
    'git commit --no-verify -m "feat: x"',
    'git commit -n -m "feat: x"',
    'git commit -nm "feat: x"',
    'git push --no-verify origin feature/x',
    'git merge --no-verify feature/x',
  ]) {
    it(command, () => blocked(command, {}, /no-verify/))
  }
})

describe('force pushes', () => {
  for (const command of [
    'git push --force',
    'git push -f origin feature/x',
    'git push -uf origin feature/x',
    'git push --force-with-lease',
    'git push --force-with-lease=feature/x:abc123 origin feature/x',
    'git push origin +feature/x',
    'cd web && git push --force',
    'bash -c "git push --force origin feature/x"',
  ]) {
    it(command, () => blocked(command, {}, /[Ff]orce/))
  }
})

describe('pushes to develop and master', () => {
  for (const command of [
    'git push origin develop',
    'git push origin master',
    'git push origin HEAD:develop',
    'git push origin feature/x:refs/heads/master',
    'git push origin --delete develop',
    'git push --all',
  ]) {
    it(command, () => blocked(command))
  }
  it('blocks a bare push from develop', () => blocked('git push', { branch: 'develop' }, /develop/))
  it('blocks push origin HEAD from master', () => blocked('git push origin HEAD', { branch: 'master' }, /master/))
  it('allows a bare push from a feature branch', () => allowed('git push', { branch: 'chore/agent-tooling' }))
})

describe('core.hooksPath', () => {
  for (const command of [
    'git config core.hooksPath /dev/null',
    'git config --local core.hooksPath ""',
    'git config --unset core.hooksPath',
    'git config unset core.hookspath',
    'git config set core.hooksPath .git/hooks',
    'git -c core.hooksPath=/dev/null commit -m "feat: x"',
    'git -c core.hooksPath= push origin feature/x',
  ]) {
    it(`blocks ${command}`, () => blocked(command, {}, /core\.hooksPath/))
  }
  for (const command of ['git config core.hooksPath', 'git config --get core.hooksPath', 'npm run agents:setup']) {
    it(`allows ${command}`, () => allowed(command))
  }
})

describe('gh pr merge', () => {
  for (const command of ['gh pr merge 31 --squash', 'gh pr merge', 'git status; gh pr merge --auto']) {
    it(command, () => blocked(command, {}, /merged by Grzegorz/))
  }
})

describe('the "gotowe" label', () => {
  for (const command of [
    'gh issue create --title x --label gotowe',
    'gh issue new --title x --label=gotowe',
    'gh issue create -l typ:feat,gotowe',
    'gh issue create -lgotowe',
    'gh issue edit 39 --add-label gotowe',
    'gh issue edit 39 --add-label "typ:feat, Gotowe"',
    'gh --repo Grzes88/MOST issue edit 39 --add-label gotowe',
    'gh issue -R Grzes88/MOST edit 39 --add-label gotowe',
    'gh issue view 39; gh issue edit 39 --add-label gotowe',
    'bash -c "gh issue edit 39 --add-label gotowe"',
    'gh pr edit 64 --add-label gotowe',
    'gh label create gotowe',
    'gh label edit zablokowane --name gotowe',
    'gh label delete gotowe --yes',
    'gh api repos/Grzes88/MOST/issues/39/labels -f "labels[]=gotowe"',
    'gh api -X PUT repos/Grzes88/MOST/issues/39/labels --raw-field labels[]=gotowe',
    'gh api repos/Grzes88/MOST/issues -f title=x -f "labels[]=gotowe"',
    'gh api repos/Grzes88/MOST/labels -f name=gotowe',
    'gh api -X DELETE repos/Grzes88/MOST/labels/gotowe',
    'echo \'{"labels":["gotowe"]}\' | gh api repos/Grzes88/MOST/issues/39/labels --input -',
  ]) {
    it(command, () => blocked(command, {}, /only by a person in the GitHub UI/))
  }
  for (const command of [
    'gh issue edit 39 --add-label "$LABEL"',
    'gh api repos/Grzes88/MOST/issues/39/labels --input missing.json',
    'gh api graphql -f query="mutation { addLabelsToLabelable(input: {}) { clientMutationId } }"',
  ]) {
    it(`refuses what it cannot check: ${command}`, () => blocked(command, {}, /Cannot check/))
  }
  it('reads the file given to --input', () => {
    const command = 'gh api repos/Grzes88/MOST/issues/39/labels --input body.json'
    blocked(command, { files: { 'body.json': '{"labels":["gotowe"]}' } }, /only by a person/)
    allowed(command, { files: { 'body.json': '{"labels":["typ:feat"]}' } })
  })
  for (const command of [
    'gh issue list --label gotowe',
    'gh label list --search gotowe',
    'gh issue create --title "Etykieta gotowe" --body "gotowe" --label typ:docs',
    'gh issue edit 39 --add-label zablokowane',
    'gh issue edit 39 --remove-label gotowe',
    'gh issue comment 39 --body "gotowe"',
    'gh api repos/Grzes88/MOST/issues?labels=gotowe',
    'gh api -X GET repos/Grzes88/MOST/issues -f labels=gotowe',
    'gh api repos/Grzes88/MOST/issues/39/comments -f body=gotowe',
    'gh api graphql -f query="{ viewer { login } }"',
  ]) {
    it(`allows ${command}`, () => allowed(command))
  }
})

describe('PowerShell commands', () => {
  it('blocks a force push after ;', () => blocked('Set-Location web; git push --force'))
  it('blocks pwsh -Command', () => blocked('pwsh -Command "git push origin master"'))
  it('blocks git.exe', () => blocked('git.exe push -f'))
  it('allows ordinary commands', () => allowed('Get-ChildItem; git status'))
})

describe('simpleCommands', () => {
  it('splits on control operators and keeps quoted text together', () => {
    assert.deepEqual(simpleCommands('a "b c" && d | e; f'), [['a', 'b c'], ['d'], ['e'], ['f']])
  })
})

describe('hook process', () => {
  const hook = join(dirname(fileURLToPath(import.meta.url)), '..', 'guard-shell.mjs')
  const run = (payload) => spawnSync(process.execPath, [hook], { input: JSON.stringify(payload), encoding: 'utf8' })

  it('exits 2 with the reason on stderr for a blocked command', () => {
    const result = run({ tool_name: 'Bash', tool_input: { command: 'gh pr merge 1' }, cwd: process.cwd() })
    assert.equal(result.status, 2)
    assert.match(result.stderr, /guard-shell/)
  })
  it('exits 0 for an allowed command', () => {
    const result = run({ tool_name: 'Bash', tool_input: { command: 'git status' }, cwd: process.cwd() })
    assert.equal(result.status, 0)
  })
  it('exits 2 for input that is not valid JSON', () => {
    for (const input of ['not json', '{"tool_name":"Bash","tool_input":{"command":"git st', '']) {
      const result = spawnSync(process.execPath, [hook], { input, encoding: 'utf8' })
      assert.equal(result.status, 2, JSON.stringify(input))
      assert.match(result.stderr, /not valid JSON/)
    }
  })
  it('exits 2 for input without a command', () => {
    for (const payload of [{}, { tool_name: 'Bash' }, { tool_name: 'Bash', tool_input: { command: ' ' } }]) {
      const result = run(payload)
      assert.equal(result.status, 2, JSON.stringify(payload))
      assert.match(result.stderr, /no command/)
    }
  })
})

describe('hook registration (.claude/settings.json)', () => {
  const settingsPath = join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'settings.json')
  const settings = JSON.parse(readFileSync(settingsPath, 'utf8'))
  const guard = settings.hooks.PreToolUse.flatMap((group) => group.hooks).find((hook) =>
    hook.args?.some((arg) => arg.endsWith('/.claude/hooks/guard-shell.mjs')),
  )

  it('runs guard-shell before Bash and PowerShell commands', () => {
    assert.ok(guard, 'guard-shell is not registered as a PreToolUse hook')
    const group = settings.hooks.PreToolUse.find((entry) => entry.hooks.includes(guard))
    assert.equal(group.matcher, 'Bash|PowerShell')
  })
  it('blocks the command when the hook itself fails (onFailure: block)', () => {
    assert.equal(guard.onFailure, 'block')
  })
})
