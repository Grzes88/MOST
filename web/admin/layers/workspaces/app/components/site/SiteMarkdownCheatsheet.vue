<script setup lang="ts">
// The syntax the shared parser supports (web/shared/markdown/markdown.ts); keep both lists in step.
const { t } = useI18n()

const rows = computed(() => [
  { syntax: t('site.cheatsheet.headingSyntax'), result: t('site.cheatsheet.heading') },
  { syntax: t('site.cheatsheet.subheadingSyntax'), result: t('site.cheatsheet.subheading') },
  { syntax: t('site.cheatsheet.boldSyntax'), result: t('site.cheatsheet.bold') },
  { syntax: t('site.cheatsheet.italicSyntax'), result: t('site.cheatsheet.italic') },
  { syntax: t('site.cheatsheet.linkSyntax'), result: t('site.cheatsheet.link') },
  { syntax: t('site.cheatsheet.mailSyntax'), result: t('site.cheatsheet.mail') },
  { syntax: t('site.cheatsheet.bulletSyntax'), result: t('site.cheatsheet.bullet') },
  { syntax: t('site.cheatsheet.numberedSyntax'), result: t('site.cheatsheet.numbered') },
  { syntax: t('site.cheatsheet.paragraphSyntax'), result: t('site.cheatsheet.paragraph') },
  { syntax: t('site.cheatsheet.escapeSyntax'), result: t('site.cheatsheet.escape') },
])
</script>

<template>
  <UCard :ui="{ header: 'flex flex-col' }" data-testid="cheatsheet">
    <template #header>
      <h2 class="text-[17px] font-semibold text-highlighted">{{ t('site.cheatsheet.title') }}</h2>
      <p class="text-sm text-muted">{{ t('site.cheatsheet.description') }}</p>
    </template>
    <dl class="grid grid-cols-[minmax(0,auto)_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
      <template v-for="row in rows" :key="row.syntax">
        <dt>
          <code class="rounded bg-pill px-1.5 py-0.5 font-mono text-[13px] break-all">{{
            row.syntax
          }}</code>
        </dt>
        <dd class="text-toned">{{ row.result }}</dd>
      </template>
    </dl>
    <p class="mt-4 text-sm text-muted">{{ t('site.cheatsheet.plainText') }}</p>
  </UCard>
</template>
