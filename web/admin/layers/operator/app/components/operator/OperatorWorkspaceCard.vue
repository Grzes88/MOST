<script setup lang="ts">
import type { DropdownMenuItem } from '@nuxt/ui'
import type { OperatorWorkspace } from '~/utils/api/types'

const props = defineProps<{ workspace: OperatorWorkspace; busy?: boolean }>()
const emit = defineEmits<{
  toggleSuspension: [workspace: OperatorWorkspace]
  editDomain: [workspace: OperatorWorkspace]
}>()

const { t, d } = useI18n()

const language = computed(() =>
  props.workspace.defaultLanguage === 'pl'
    ? t('language.pl')
    : props.workspace.defaultLanguage === 'en'
      ? t('language.en')
      : props.workspace.defaultLanguage,
)

const actions = computed<DropdownMenuItem[]>(() => [
  {
    label: t('operator.workspaces.editDomain'),
    icon: 'i-lucide-globe',
    onSelect: () => emit('editDomain', props.workspace),
  },
  props.workspace.isSuspended
    ? {
        label: t('operator.workspaces.resume'),
        icon: 'i-lucide-play',
        onSelect: () => emit('toggleSuspension', props.workspace),
      }
    : {
        label: t('operator.workspaces.suspend'),
        icon: 'i-lucide-pause',
        color: 'error' as const,
        onSelect: () => emit('toggleSuspension', props.workspace),
      },
])
</script>

<template>
  <article class="flex flex-col gap-3.5 rounded-lg border border-default bg-default p-5">
    <div class="flex items-center gap-3">
      <span
        class="flex size-11 shrink-0 items-center justify-center rounded-md font-bold text-white"
        :style="{ backgroundColor: tileColor(workspace.slug) }"
        aria-hidden="true"
      >
        {{ initials(workspace.name) }}
      </span>
      <div class="flex min-w-0 flex-col">
        <h2 class="truncate text-[17px] font-semibold text-highlighted">{{ workspace.name }}</h2>
        <span class="truncate text-[13px] text-muted">
          {{ workspace.industry ?? t('operator.workspaces.noIndustry') }}
        </span>
      </div>
      <UDropdownMenu :items="actions" :content="{ align: 'end' }">
        <UButton
          class="ms-auto max-md:size-11 max-md:justify-center"
          color="neutral"
          variant="ghost"
          size="md"
          icon="i-lucide-ellipsis-vertical"
          :disabled="busy"
          :aria-label="t('operator.workspaces.actionsOf', { name: workspace.name })"
        />
      </UDropdownMenu>
    </div>

    <div class="flex flex-wrap gap-1.5">
      <UBadge
        :color="workspace.isSuspended ? 'warning' : 'success'"
        variant="subtle"
        class="rounded-full"
      >
        {{
          workspace.isSuspended
            ? t('operator.workspaces.suspended')
            : t('operator.workspaces.active')
        }}
      </UBadge>
      <UBadge v-if="workspace.isDemo" color="neutral" variant="subtle" class="rounded-full">
        {{ t('operator.workspaces.demo') }}
      </UBadge>
    </div>

    <dl class="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 border-t border-muted pt-3 text-[13px]">
      <dt class="text-muted">{{ t('operator.workspaces.slug') }}</dt>
      <dd class="truncate text-toned">{{ workspace.slug }}</dd>
      <dt class="text-muted">{{ t('operator.workspaces.language') }}</dt>
      <dd class="text-toned">{{ language }}</dd>
      <dt class="text-muted">{{ t('operator.workspaces.domain') }}</dt>
      <dd class="truncate text-toned" data-testid="site-domain">
        {{ workspace.siteDomain ?? t('operator.workspaces.noDomain') }}
      </dd>
      <dt class="text-muted">{{ t('operator.workspaces.createdAt') }}</dt>
      <dd class="text-toned">{{ d(new Date(workspace.createdAt), 'date') }}</dd>
    </dl>

    <UButton
      :to="useMostLink('workspace.overview', { workspace: workspace.slug })"
      block
      icon="i-lucide-log-in"
      :label="t('operator.workspaces.enter')"
    />
  </article>
</template>
