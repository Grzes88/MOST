<script setup lang="ts">
import type { DropdownMenuItem, TableColumn } from '@nuxt/ui'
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
const ownerCount = computed(() => props.members.filter((m) => m.role === 'Owner').length)
/** The only owner cannot be removed (the API refuses it), so the button is not offered. */
const canRemove = (member: Member) =>
  props.canDelete && !touchesOwner(member) && !(member.role === 'Owner' && ownerCount.value <= 1)

const columns = computed<TableColumn<Member>[]>(() => [
  { accessorKey: 'displayName', header: t('members.person') },
  { accessorKey: 'role', header: t('members.role') },
  { accessorKey: 'requiresPublishApproval', header: t('members.publishApproval') },
  { accessorKey: 'createdAt', header: t('members.since') },
  ...(props.canDelete ? [{ id: 'actions', header: '' }] : []),
])

/** Phone: the actions of a card in its "⋯" menu. */
const actions = (member: Member): DropdownMenuItem[] => [
  {
    label: t('members.remove'),
    icon: 'i-lucide-trash-2',
    color: 'error',
    onSelect: () => emit('remove', member),
  },
]
</script>

<template>
  <div>
    <!-- From md: the table. -->
    <UTable
      data-testid="member-table"
      class="hidden md:block"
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
          v-if="canRemove(row.original)"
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

    <!-- Below md: one card per member, no horizontal scrolling. -->
    <div data-testid="member-cards" class="md:hidden">
      <div v-if="loading && members.length === 0" class="flex flex-col gap-3 p-4">
        <USkeleton v-for="i in 3" :key="i" class="h-24 rounded-md" />
      </div>
      <p v-else-if="members.length === 0" class="p-4 text-center text-sm text-muted">
        {{ t('members.empty') }}
      </p>
      <ul v-else class="divide-y divide-default">
        <li
          v-for="member in members"
          :key="member.id"
          data-testid="member-card"
          class="flex flex-col gap-3 p-4"
        >
          <div class="flex items-start gap-2">
            <div class="flex min-w-0 flex-1 flex-col">
              <strong class="truncate font-semibold text-highlighted">{{
                member.displayName
              }}</strong>
              <span class="truncate text-[13px] text-muted">{{ member.email }}</span>
            </div>
            <UDropdownMenu
              v-if="canRemove(member)"
              :items="actions(member)"
              :content="{ align: 'end' }"
            >
              <UButton
                color="neutral"
                variant="ghost"
                icon="i-lucide-ellipsis-vertical"
                class="-me-2 -mt-1 size-11 shrink-0 justify-center"
                :disabled="busy"
                :aria-label="t('members.actionsOf', { name: member.displayName })"
              />
            </UDropdownMenu>
          </div>
          <div class="flex flex-wrap items-center gap-x-4 gap-y-2">
            <MemberRoleSelect
              v-if="canEdit && !touchesOwner(member)"
              :model-value="member.role"
              :roles="assignableRoles"
              :disabled="busy"
              :label="t('members.roleOf', { name: member.displayName })"
              @update:model-value="(role) => emit('changeRole', member, role)"
            />
            <UBadge v-else color="neutral" variant="soft" class="rounded-full bg-pill px-2.5 py-1">
              {{ roleLabel(member.role) }}
            </UBadge>
            <span class="text-[13px] text-muted">
              {{ t('members.sinceDate', { date: d(new Date(member.createdAt), 'date') }) }}
            </span>
          </div>
          <UCheckbox
            :model-value="member.requiresPublishApproval"
            :disabled="busy || !canEdit || touchesOwner(member)"
            :label="t('members.publishApproval')"
            :ui="{ root: 'min-h-11 items-center' }"
            @update:model-value="(value) => emit('changeApproval', member, value === true)"
          />
        </li>
      </ul>
    </div>
  </div>
</template>
