// The permission rules of .claude/settings.json (CLAUDE.md, "Narzędzia agenta"): reading and routine work (own branch push, PRs, issues, git rm) never ask; costly, public or irreversible actions ask; forbidden commands are blocked.
// Claude Code's own matcher cannot run here, so this models its documented behaviour: deny, then ask, then allow;
// `*` matches any text; every part of a compound command must be allowed, one deny or ask part is enough.

import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { describe, it } from 'node:test'
import { fileURLToPath } from 'node:url'
import { REQUIRED_AUTHOR } from '../../../.githooks/lib/git-rules.mjs'
import { checkCommand, simpleCommands } from '../guard-shell.mjs'

const settingsPath = join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'settings.json')
const { permissions } = JSON.parse(readFileSync(settingsPath, 'utf8'))

const context = {
  cwd: '/repo',
  authorIdent: () => `${REQUIRED_AUTHOR} 1796759760 +0100`,
  currentBranch: () => 'feature/39-api-bloga',
  readFile: () => '',
}

const patterns = (list, tool) =>
  permissions[list]
    .filter((rule) => rule.startsWith(`${tool}(`))
    .map((rule) => rule.slice(tool.length + 1, -1))

const matches = (pattern, command) =>
  new RegExp(`^${pattern.replace(/[.+?^${}()|[\]\\]/g, '\\$&').replaceAll('*', '.*')}$`, 's').test(command)

function decide(command, tool) {
  const parts = simpleCommands(command).map((words) => words.join(' '))
  const matching = (list, part) => patterns(list, tool).some((pattern) => matches(pattern, part))
  if (checkCommand(command, context) || parts.some((part) => matching('deny', part))) return 'blocked'
  if (parts.some((part) => matching('ask', part))) return 'ask'
  return parts.every((part) => matching('allow', part)) ? 'allow' : 'default'
}

const expectations = {
  allow: [
    'git status',
    'git status -sb',
    'git diff --stat',
    'git log --oneline -5',
    'git show HEAD',
    'git fetch --prune',
    'git pull --ff-only',
    'git add -A',
    'git commit -m "feat: x"',
    'git switch develop',
    'git switch -c feature/39-api-bloga',
    'git checkout -b feature/39-api-bloga',
    'git branch',
    'git branch -vv',
    'git branch feature/x',
    'git rebase origin/develop',
    'git stash',
    'git stash pop',
    'npm run lint',
    'npx vitest run',
    'npx nuxt typecheck',
    'dotnet build',
    'dotnet test',
    'dotnet format',
    'dotnet restore --locked-mode',
    'gh pr view 38',
    'gh pr list',
    'gh pr checks 38',
    'gh pr diff 38',
    'gh pr status',
    'gh issue view 39 --json title,body',
    'gh issue list --label gotowe',
    'gh run view 1',
    'gh run list',
    'gh run watch 1',
    'gh release view v0.6.0',
    'gh release list',
    'gh label list',
    'gh project view 5 --owner Grzes88',
    'gh project item-list 5 --owner Grzes88',
    'gh project field-list 5 --owner Grzes88',
    'gh project item-add 5 --owner Grzes88 --url https://github.com/Grzes88/MOST/issues/39',
    'gh project item-edit 5 --owner Grzes88 --field Status --value "W toku"',
    'git push -u origin feature/39-api-bloga',
    'git push',
    'git branch -D feature/x',
    'git branch -d feature/x',
    'git branch --delete feature/x',
    'git checkout -- README.md',
    'git checkout HEAD -- README.md',
    'git restore README.md',
    'git restore --staged README.md',
    'git rm docs/old.md',
    'git rm -r docs/old',
    'gh pr create --base develop --title x',
    'gh pr edit 38 --title x',
    'gh pr edit 38 --add-label obszar:api',
    'gh pr comment 38 --body x',
    'gh pr ready 38',
    'gh issue create --title x',
    'gh issue edit 39 --title x',
    'gh issue edit 39 --add-label typ:fix',
    'gh issue comment 39 --body x',
    'gh issue close 39',
    'gh issue reopen 39',
    'git fetch && git status && git log --oneline -5',
    'git status && git push',
    'gh issue view 39; gh pr list; gh run list',
    'gh issue view 39; gh issue close 39',
  ],
  ask: [
    'git push -u origin release/v1.2.0',
    'git push origin v1.2.0',
    'git push --tags',
    'git push origin refs/tags/v1.2.0',
    'git branch -f feature/x HEAD~1',
    'git stash drop',
    'git stash clear',
    'git switch -f develop',
    'git switch --force develop',
    'git switch --discard-changes develop',
    'git switch develop --discard-changes',
    'git switch -C feature/x',
    'git checkout .',
    'git checkout -f develop',
    'git reset --hard',
    'git reset HEAD~1 --hard',
    'git clean -fd',
    'git rm -f docs/old.md',
    'git rm -rf docs/old',
    'gh pr create --base master --head release/v1.2.0',
    'gh issue delete 39',
    'gh issue transfer 39 other/repo',
    'gh issue develop 39',
    'gh release create v1.0.0',
    'gh release edit v1.0.0',
    'gh release delete v1.0.0',
    'gh label delete x',
    'gh api repos/Grzes88/MOST',
    'gh workflow run infra.yml',
    'gh run rerun 1',
    'gh run cancel 1',
    'gh project delete 5 --owner Grzes88',
    'gh secret list',
    'az group list',
    'npm install lodash',
    'npm i lodash',
    'npm add lodash',
    'npx nuxt module add image',
    'dotnet add src/Most.Api package Foo',
    'rm -rf dist',
    'git status && git push origin release/v1.2.0',
  ],
  blocked: [
    'git push origin develop',
    'git push origin master',
    'git push origin HEAD:develop',
    'git push --force',
    'git push --force-with-lease origin feature/x',
    'git push -f origin feature/x',
    'git push --no-verify',
    'git commit --no-verify -m "feat: x"',
    'gh pr merge 38',
    'gh issue edit 39 --add-label gotowe',
    'gh label create gotowe',
    'az group delete --name x',
    'git status && git push origin develop',
  ],
}

for (const tool of ['Bash', 'PowerShell']) {
  describe(`permissions: ${tool}`, () => {
    for (const [expected, commands] of Object.entries(expectations)) {
      for (const command of commands) {
        it(`${expected}: ${command}`, () => assert.equal(decide(command, tool), expected))
      }
    }
  })
}

describe('permissions', () => {
  it('asks before Remove-Item and its aliases in PowerShell', () => {
    for (const command of ['Remove-Item -Recurse dist', 'ri dist', 'del a.txt', 'rd dist', 'rmdir dist']) {
      assert.equal(decide(command, 'PowerShell'), 'ask', command)
    }
  })
  it('has the same rules for Bash and PowerShell, apart from deleting files', () => {
    const deleting = /^(rm|Remove-Item|ri|del|erase|rd|rmdir) /
    for (const list of ['allow', 'ask', 'deny']) {
      const [bash, powershell] = ['Bash', 'PowerShell'].map((tool) =>
        patterns(list, tool).filter((pattern) => !deleting.test(pattern)),
      )
      assert.deepEqual(bash, powershell, list)
    }
  })
  it('asks before editing the agent tools and the git hooks', () => {
    for (const path of ['.claude/**', '.githooks/**', '.mcp.json']) {
      assert.ok(permissions.ask.includes(`Edit(./${path})`), path)
    }
  })
  it('denies reading secrets', () => {
    for (const rule of ['Read(**/.env*)', 'Read(~/.azure/**)', 'Read(~/.ssh/**)', 'Read(~/.git-credentials)']) {
      assert.ok(permissions.deny.includes(rule), rule)
    }
  })
})
