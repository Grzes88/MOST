<script setup lang="ts">
import type { TableColumn } from '@nuxt/ui'
import type { Member, WorkspaceRole } from '~/utils/api/types'

const props = defineProps<{
  members: Member[]
  /** Roles the current user may give (Owner only for an owner or the operator). */
  assignableRoles: readonly WorkspaceRole[]
  /** Owner memberships can be changed or removed only by an owner (the API enforces the same). */
  canTouchOwners: boolean
  canEdit: boolean
  canDelete: boolean
  loading?: boolean
  busy?: boolean
}>()

const emit = defineEmits<{
  changeRole: [member: Member, role: WorkspaceRole]
  changeApproval: [member: Member, required: boolean]
  remove: [member: Member]
}>()

const { t, d } = useI18n()
const roleLabel = useRoleLabel()

const touchesOwner = (member: Member) => member.role === 'Owner' && !props.canTouchOwners

const columns = computed<TableColumn<Member>[]>(() => [
  { accessorKey: 'displayName', header: t('members.person') },
  { accessorKey: 'role', header: t('members.role') },
  { accessorKey: 'requiresPublishApproval', header: t('members.publishApproval') },
  { accessorKey: 'createdAt', header: t('members.since') },
  ...(props.canDelete ? [{ id: 'actions', header: '' }] : []),
])
</script>

<template>
  <UTable
    :data="members"
    :columns="columns"
    :loading="loading"
    :empty="t('members.empty')"
    :ui="{ th: 'font-medium text-muted', td: 'py-3' }"
  >
    <template #displayName-cell="{ row }">
      <div class="flex flex-col">
        <strong class="font-semibold text-highlighted">{{ row.original.displayName }}</strong>
        <span class="text-[13px] text-muted">{{ row.original.email }}</span>
      </div>
    </template>
    <template #role-cell="{ row }">
      <MemberRoleSelect
        v-if="canEdit && !touchesOwner(row.original)"
        :model-value="row.original.role"
        :roles="assignableRoles"
        :disabled="busy"
        :label="t('members.roleOf', { name: row.original.displayName })"
        @update:model-value="(role) => emit('changeRole', row.original, role)"
      />
      <UBadge v-else color="neutral" variant="soft" class="rounded-full bg-pill px-2.5 py-1">
        {{ roleLabel(row.original.role) }}
      </UBadge>
    </template>
    <template #requiresPublishApproval-cell="{ row }">
      <UCheckbox
        :model-value="row.original.requiresPublishApproval"
        :disabled="busy || !canEdit || touchesOwner(row.original)"
        :aria-label="t('members.publishApprovalOf', { name: row.original.displayName })"
        @update:model-value="(value) => emit('changeApproval', row.original, value === true)"
      />
    </template>
    <template #createdAt-cell="{ row }">
      {{ d(new Date(row.original.createdAt), 'date') }}
    </template>
    <template #actions-cell="{ row }">
      <UButton
        v-if="!touchesOwner(row.original)"
        color="error"
        variant="ghost"
        size="md"
        icon="i-lucide-trash-2"
        :label="t('members.remove')"
        :disabled="busy"
        @click="emit('remove', row.original)"
      />
    </template>
  </UTable>
</template>
