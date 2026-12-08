<script setup lang="ts">
import type { Member, WorkspaceRole } from '~/utils/api/types'

definePageMeta({ name: 'workspace.members', permission: { area: 'Members', action: 'View' } })

const { t, n } = useI18n()
const api = useApi()
const toast = useToast()
const session = useSessionStore()
const workspace = useWorkspaceStore()
const apiError = useApiError()

// The parent page renders this one only once the middleware has opened the workspace from the route.
const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const { data, status, refresh } = await useAsyncData(
  () => `members-${workspaceId.value}`,
  () => api.members.list(workspaceId.value),
)
const members = computed(() => data.value?.items ?? [])
const totalCount = computed(() => data.value?.totalCount ?? 0)

/** Owner can be granted, taken away or removed only by an owner or the operator (the API enforces the same). */
const canTouchOwners = computed(() => workspace.isOwner || session.isOperator)
const assignableRoles = computed<WorkspaceRole[]>(() =>
  canTouchOwners.value ? ['Owner', 'Editor', 'Viewer'] : ['Editor', 'Viewer'],
)

const busy = ref(false)
const adding = ref(false)
const removing = ref<Member | null>(null)
const addForm = useTemplateRef('addForm')

/** Runs a change, reloads the list and, when it touched the user's own membership, their permissions. */
async function run(action: () => Promise<unknown>, affectsMe = false): Promise<boolean> {
  busy.value = true
  try {
    await action()
    await refresh()
    if (affectsMe) {
      await Promise.all([workspace.reload(), session.loadMe()])
    }
    return true
  } catch (error) {
    apiError.notify(error)
    return false
  } finally {
    busy.value = false
  }
}

async function add(values: { email: string; role: WorkspaceRole }): Promise<void> {
  busy.value = true
  try {
    await api.members.add(workspaceId.value, values.email, values.role)
    adding.value = false
    toast.add({ title: t('members.added', { email: values.email }), color: 'success' })
    await refresh()
  } catch (error) {
    const fields = apiFieldErrors(error, {
      'workspaces.account_not_found': 'email',
      'workspaces.already_member': 'email',
    })
    if (fields.length > 0) {
      addForm.value?.setErrors(fields)
    } else {
      apiError.notify(error)
    }
  } finally {
    busy.value = false
  }
}

function changeRole(member: Member, role: WorkspaceRole): Promise<boolean> {
  return run(
    () => api.members.change(workspaceId.value, member.id, role, member.requiresPublishApproval),
    member.userId === session.me?.id,
  )
}

function changeApproval(member: Member, required: boolean): Promise<boolean> {
  return run(() => api.members.change(workspaceId.value, member.id, member.role, required))
}

async function confirmRemove(): Promise<void> {
  const member = removing.value
  if (!member) {
    return
  }
  removing.value = null
  const removed = await run(
    () => api.members.remove(workspaceId.value, member.id),
    member.userId === session.me?.id,
  )
  if (removed) {
    toast.add({ title: t('members.removed', { name: member.displayName }), color: 'success' })
  }
}
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader
      :title="t('members.title')"
      :description="t('members.count', { count: n(totalCount, 'integer') }, totalCount)"
    >
      <template #actions>
        <UButton
          v-if="workspace.can('Members', 'Create')"
          icon="i-lucide-plus"
          :label="t('members.add')"
          @click="adding = true"
        />
      </template>
    </AppPageHeader>

    <UCard :ui="{ body: 'p-0 sm:p-0' }">
      <UAlert
        v-if="status === 'error'"
        color="error"
        variant="subtle"
        :title="t('members.loadFailed')"
        class="m-4"
      />
      <MemberTable
        v-else
        :members="members"
        :assignable-roles="assignableRoles"
        :can-touch-owners="canTouchOwners"
        :can-edit="workspace.can('Members', 'Edit')"
        :can-delete="workspace.can('Members', 'Delete')"
        :loading="status === 'pending'"
        :busy="busy"
        @change-role="changeRole"
        @change-approval="changeApproval"
        @remove="(member) => (removing = member)"
      />
    </UCard>

    <UModal
      v-model:open="adding"
      :title="t('members.addTitle')"
      :description="t('members.addHint')"
    >
      <template #body>
        <MemberAddForm ref="addForm" :roles="assignableRoles" :busy="busy" @submit="add">
          <template #cancel>
            <UButton
              color="neutral"
              variant="outline"
              :label="t('common.cancel')"
              @click="adding = false"
            />
          </template>
        </MemberAddForm>
      </template>
    </UModal>

    <UModal
      :open="removing !== null"
      :title="t('members.removeTitle')"
      :description="removing ? t('members.confirmRemove', { name: removing.displayName }) : ''"
      @update:open="(open) => !open && (removing = null)"
    >
      <template #footer>
        <div class="flex w-full justify-end gap-2">
          <UButton
            color="neutral"
            variant="outline"
            :label="t('common.cancel')"
            @click="removing = null"
          />
          <UButton
            color="error"
            icon="i-lucide-trash-2"
            :label="t('members.remove')"
            @click="confirmRemove"
          />
        </div>
      </template>
    </UModal>
  </div>
</template>
