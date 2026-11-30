<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'
import {
  getWorkspaces,
  resumeWorkspace,
  suspendWorkspace,
  type OperatorWorkspace,
} from '@/api/operator'
import NewWorkspaceForm from '@/components/NewWorkspaceForm.vue'
import { useApiError } from '@/composables/useApiError'
import { useSessionStore } from '@/stores/session'

const { t, d, n } = useI18n()
const session = useSessionStore()
const error = useApiError()

const search = ref('')
const page = ref(1)
const totalPages = ref(1)
const totalCount = ref(0)
const workspaces = ref<OperatorWorkspace[]>([])
const showForm = ref(false)
const busy = ref(false)

const hasPrevious = computed(() => page.value > 1)
const hasNext = computed(() => page.value < totalPages.value)

async function load(): Promise<void> {
  busy.value = true
  error.clear()
  try {
    const result = await getWorkspaces(search.value, page.value)
    workspaces.value = result.items
    totalPages.value = Math.max(result.totalPages, 1)
    totalCount.value = result.totalCount
  } catch (e) {
    error.show(e)
  } finally {
    busy.value = false
  }
}

function find(): Promise<void> {
  page.value = 1
  return load()
}

function go(delta: number): Promise<void> {
  page.value += delta
  return load()
}

async function toggle(workspace: OperatorWorkspace): Promise<void> {
  busy.value = true
  error.clear()
  try {
    await (workspace.isSuspended ? resumeWorkspace(workspace.id) : suspendWorkspace(workspace.id))
    await Promise.all([load(), session.loadMe()])
  } catch (e) {
    error.show(e)
  } finally {
    busy.value = false
  }
}

async function created(): Promise<void> {
  showForm.value = false
  await Promise.all([find(), session.loadMe()])
}

onMounted(load)
</script>

<template>
  <main class="page">
    <h1>{{ t('operator.workspaces') }}</h1>

    <div class="toolbar">
      <form class="toolbar__search" @submit.prevent="find">
        <input
          v-model="search"
          type="search"
          :aria-label="t('operator.searchWorkspaces')"
          :placeholder="t('operator.searchWorkspaces')"
        />
        <button type="submit" :disabled="busy">{{ t('operator.search') }}</button>
      </form>
      <button type="button" @click="showForm = !showForm">{{ t('operator.newWorkspace') }}</button>
      <RouterLink :to="{ name: 'operator-new-user' }">{{ t('operator.newUser') }}</RouterLink>
    </div>

    <NewWorkspaceForm v-if="showForm" @created="created" />

    <p v-if="error.message.value" class="error" role="alert">{{ error.message.value }}</p>
    <p>{{ t('operator.workspaceCount', { count: n(totalCount, 'integer') }, totalCount) }}</p>

    <table class="list">
      <thead>
        <tr>
          <th>{{ t('operator.name') }}</th>
          <th>{{ t('operator.slug') }}</th>
          <th>{{ t('operator.language') }}</th>
          <th>{{ t('operator.status') }}</th>
          <th>{{ t('operator.createdAt') }}</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="workspace in workspaces" :key="workspace.id">
          <td>
            <RouterLink :to="{ name: 'workspace', params: { workspaceId: workspace.id } }">
              {{ workspace.name }}
            </RouterLink>
          </td>
          <td>{{ workspace.slug }}</td>
          <td>{{ workspace.defaultLanguage }}</td>
          <td>{{ workspace.isSuspended ? t('operator.suspended') : t('operator.active') }}</td>
          <td>{{ d(new Date(workspace.createdAt), 'date') }}</td>
          <td>
            <button type="button" :disabled="busy" @click="toggle(workspace)">
              {{ workspace.isSuspended ? t('operator.resume') : t('operator.suspend') }}
            </button>
          </td>
        </tr>
      </tbody>
    </table>

    <nav class="pager" :aria-label="t('operator.pages')">
      <button type="button" :disabled="busy || !hasPrevious" @click="go(-1)">
        {{ t('operator.previous') }}
      </button>
      <span>{{ t('operator.pageOf', { page, total: totalPages }) }}</span>
      <button type="button" :disabled="busy || !hasNext" @click="go(1)">
        {{ t('operator.next') }}
      </button>
    </nav>
  </main>
</template>

<style scoped>
.page {
  padding-block: 1.5rem;
  padding-inline: 1.5rem;
}

.toolbar,
.toolbar__search,
.pager {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
  margin-block-end: 1rem;
}

.list {
  border-collapse: collapse;
  inline-size: 100%;
}

.list th,
.list td {
  padding-block: 0.5rem;
  padding-inline: 0.75rem;
  border-block-end: 1px solid #eee;
  text-align: start;
}

.error {
  color: #b00020;
}
</style>
