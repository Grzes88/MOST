<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import type { WorkspaceRole } from '@/api/account'
import { addMember, changeMember, getMembers, removeMember, type Member } from '@/api/members'
import { useApiError } from '@/composables/useApiError'
import { useRoleLabel } from '@/composables/useRoleLabel'
import { useSessionStore } from '@/stores/session'
import { useWorkspaceStore } from '@/stores/workspace'

const { t, d, n } = useI18n()
const roleLabel = useRoleLabel()
const session = useSessionStore()
const workspace = useWorkspaceStore()
const { current, isOwner } = storeToRefs(workspace)
const error = useApiError()

const members = ref<Member[]>([])
const totalCount = ref(0)
const newEmail = ref('')
const newRole = ref<WorkspaceRole>('Viewer')
const busy = ref(false)

const workspaceId = computed(() => current.value?.workspaceId ?? '')
const canCreate = computed(() => workspace.can('Members', 'Create'))
const canEdit = computed(() => workspace.can('Members', 'Edit'))
const canDelete = computed(() => workspace.can('Members', 'Delete'))

/** Owner can be granted, taken away or removed only by an owner (the API enforces the same). */
const assignableRoles = computed<WorkspaceRole[]>(() =>
  isOwner.value ? ['Owner', 'Editor', 'Viewer'] : ['Editor', 'Viewer'],
)
const touchesOwner = (member: Member) => member.role === 'Owner' && !isOwner.value

async function load(): Promise<void> {
  const page = await getMembers(workspaceId.value)
  members.value = page.items
  totalCount.value = page.totalCount
}

async function run(action: () => Promise<unknown>, affectsMe = false): Promise<void> {
  busy.value = true
  error.clear()
  try {
    await action()
    await load()
    if (affectsMe) {
      // The user's own role changed: refresh what they may do and the switcher.
      await Promise.all([workspace.reload(), session.loadMe()])
    }
  } catch (e) {
    error.show(e)
  } finally {
    busy.value = false
  }
}

function add(): Promise<void> {
  return run(async () => {
    await addMember(workspaceId.value, newEmail.value, newRole.value)
    newEmail.value = ''
    newRole.value = 'Viewer'
  })
}

function changeRole(member: Member, event: Event): Promise<void> {
  const role = (event.target as HTMLSelectElement).value as WorkspaceRole
  return run(
    () => changeMember(workspaceId.value, member.id, role, member.requiresPublishApproval),
    member.userId === session.me?.id,
  )
}

function changeApproval(member: Member, event: Event): Promise<void> {
  const required = (event.target as HTMLInputElement).checked
  return run(() => changeMember(workspaceId.value, member.id, member.role, required))
}

function remove(member: Member): Promise<void> {
  if (!window.confirm(t('members.confirmRemove', { name: member.displayName }))) {
    return Promise.resolve()
  }
  return run(() => removeMember(workspaceId.value, member.id), member.userId === session.me?.id)
}

onMounted(() => run(load))
</script>

<template>
  <main>
    <h1>{{ t('members.title') }}</h1>
    <p>{{ t('members.count', { count: n(totalCount, 'integer') }, totalCount) }}</p>

    <p v-if="error.message.value" class="error" role="alert">{{ error.message.value }}</p>

    <form v-if="canCreate" class="add" @submit.prevent="add">
      <label>
        <span>{{ t('members.email') }}</span>
        <input v-model="newEmail" type="email" required />
      </label>
      <label>
        <span>{{ t('members.role') }}</span>
        <select v-model="newRole">
          <option v-for="role in assignableRoles" :key="role" :value="role">
            {{ roleLabel(role) }}
          </option>
        </select>
      </label>
      <button type="submit" :disabled="busy">{{ t('members.add') }}</button>
    </form>

    <table class="members">
      <thead>
        <tr>
          <th>{{ t('members.name') }}</th>
          <th>{{ t('members.email') }}</th>
          <th>{{ t('members.role') }}</th>
          <th>{{ t('members.publishApproval') }}</th>
          <th>{{ t('members.since') }}</th>
          <th v-if="canDelete"></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="member in members" :key="member.id">
          <td>{{ member.displayName }}</td>
          <td>{{ member.email }}</td>
          <td>
            <select
              v-if="canEdit && !touchesOwner(member)"
              :value="member.role"
              :disabled="busy"
              :aria-label="t('members.role')"
              @change="changeRole(member, $event)"
            >
              <option v-for="role in assignableRoles" :key="role" :value="role">
                {{ roleLabel(role) }}
              </option>
            </select>
            <span v-else>{{ roleLabel(member.role) }}</span>
          </td>
          <td>
            <input
              type="checkbox"
              :checked="member.requiresPublishApproval"
              :disabled="busy || !canEdit || touchesOwner(member)"
              :aria-label="t('members.publishApproval')"
              @change="changeApproval(member, $event)"
            />
          </td>
          <td>{{ d(new Date(member.createdAt), 'date') }}</td>
          <td v-if="canDelete">
            <button
              v-if="!touchesOwner(member)"
              type="button"
              :disabled="busy"
              @click="remove(member)"
            >
              {{ t('members.remove') }}
            </button>
          </td>
        </tr>
      </tbody>
    </table>
  </main>
</template>

<style scoped>
.error {
  color: #b00020;
}

.add {
  display: flex;
  flex-wrap: wrap;
  align-items: end;
  gap: 1rem;
  margin-block-end: 1.5rem;
}

.add label {
  display: grid;
  gap: 0.25rem;
}

.members {
  border-collapse: collapse;
  inline-size: 100%;
}

.members th,
.members td {
  padding-block: 0.5rem;
  padding-inline: 0.75rem;
  border-block-end: 1px solid #eee;
  text-align: start;
}
</style>
