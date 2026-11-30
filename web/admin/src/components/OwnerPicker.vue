<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { searchUsers, type OperatorUser } from '@/api/operator'
import { useApiError } from '@/composables/useApiError'

const selected = defineModel<OperatorUser | null>({ required: true })
const { t } = useI18n()
const error = useApiError()

const search = ref('')
const results = ref<OperatorUser[]>([])
const searched = ref(false)

async function find(): Promise<void> {
  error.clear()
  try {
    results.value = (await searchUsers(search.value)).items
    searched.value = true
  } catch (e) {
    results.value = []
    error.show(e)
  }
}

function pick(user: OperatorUser): void {
  selected.value = user
  results.value = []
  searched.value = false
}
</script>

<template>
  <fieldset class="owner-picker">
    <legend>{{ t('operator.owner') }}</legend>
    <p v-if="selected" class="owner-picker__selected">
      <span>{{
        t('operator.ownerSelected', { name: selected.displayName, email: selected.email })
      }}</span>
      <button type="button" @click="selected = null">{{ t('operator.change') }}</button>
    </p>
    <template v-else>
      <div class="owner-picker__search">
        <input
          v-model="search"
          type="search"
          :aria-label="t('operator.searchUsers')"
          :placeholder="t('operator.searchUsers')"
          @keydown.enter.prevent="find"
        />
        <button type="button" @click="find">{{ t('operator.search') }}</button>
      </div>
      <ul v-if="results.length > 0" class="owner-picker__results">
        <li v-for="user in results" :key="user.id">
          <button type="button" @click="pick(user)">
            {{ t('operator.userOption', { name: user.displayName, email: user.email }) }}
          </button>
        </li>
      </ul>
      <p v-else-if="searched">{{ t('operator.noUsers') }}</p>
      <p v-if="error.message.value" class="owner-picker__error" role="alert">
        {{ error.message.value }}
      </p>
    </template>
  </fieldset>
</template>

<style scoped>
.owner-picker {
  display: grid;
  gap: 0.5rem;
}

.owner-picker__search,
.owner-picker__selected {
  display: flex;
  gap: 0.5rem;
  align-items: center;
  margin: 0;
}

.owner-picker__results {
  margin: 0;
  padding-inline-start: 0;
  list-style: none;
}

.owner-picker__results button {
  text-align: start;
}

.owner-picker__error {
  margin: 0;
  color: #b00020;
}
</style>
