<script setup>
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { api } from './api'

function calendarDate() {
  const local = new Date()
  const adjusted = new Date(local.getTime() - local.getTimezoneOffset() * 60_000)
  return adjusted.toISOString().slice(0, 10)
}

const today = calendarDate()
const employee = ref(null)
const booting = ref(true)
const registering = ref(false)
const credentials = ref({ name: '', login: '', password: '' })
const tab = ref('journal')
const filter = ref('day')
const selectedDay = ref(today)
const selectedMonth = ref(today.slice(0, 7))
const page = ref(1)
const projects = ref([])
const tasks = ref([])
const journal = ref(null)
const loading = ref(false)
const busy = ref(false)
const message = ref('')
const error = ref('')
const dialog = ref(null)
const modal = ref(null)
const formError = ref('')
const form = ref({})
let journalRequest = 0

const tabs = [
  { id: 'journal', name: 'Журнал', icon: '◷' },
  { id: 'projects', name: 'Проекты', icon: '▤' },
  { id: 'tasks', name: 'Задачи', icon: '☷' },
]
const filters = [
  { id: 'day', name: 'День' }, { id: 'month', name: 'Месяц' }, { id: 'all', name: 'Всё время' },
]
const statusText = { below: 'Ниже нормы', met: 'Норма выполнена', above: 'Выше нормы' }
const kinds = {
  entry: { path: 'time-entries', title: 'Проводка', newTitle: 'Добавить проводку' },
  project: { path: 'projects', title: 'Проект', newTitle: 'Добавить проект' },
  task: { path: 'tasks', title: 'Задача', newTitle: 'Добавить задачу' },
}
const decimalHours = /^(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$/
const activeTasks = computed(() => tasks.value.filter(item => item.isActive))
const taskGroups = computed(() => projects.value.map(project => ({
  ...project,
  tasks: activeTasks.value.filter(task => task.projectId === project.id),
})).filter(project => project.tasks.length))
const periodSelected = computed(() => filter.value === 'all' ||
  Boolean(filter.value === 'day' ? selectedDay.value : selectedMonth.value))
const day = computed(() => journal.value?.day)
const avatar = computed(() => employee.value?.name.trim().split(/\s+/).slice(0, 2)
  .map(word => word[0].toUpperCase()).join(''))
const rows = computed(() => journal.value?.items ?? [])
const lastPage = computed(() => Math.max(1, Math.ceil((journal.value?.totalCount ?? 0) / (journal.value?.pageSize ?? 25))))
const formatHours = new Intl.NumberFormat('ru-RU', { maximumSignificantDigits: 16 }).format
const formatDay = new Intl.DateTimeFormat('ru-RU', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
const displayDate = value => formatDay.format(new Date(value + 'T12:00:00'))
const formatRowDate = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'short', year: 'numeric' })
const displayRowDate = value => formatRowDate.format(new Date(value + 'T12:00:00'))

const heading = computed(() => {
  if (tab.value === 'projects') return ['Проекты', 'Справочник проектов компании', 'project']
  if (tab.value === 'tasks') return ['Задачи', 'Справочник задач по проектам', 'task']
  return ['Рабочее время', 'Ваш журнал списания часов по задачам', 'entry']
})

function handleError(failure, target = error) {
  if (employee.value && failure.status === 401) {
    clearSession()
    error.value = 'Сессия истекла. Войдите снова.'
    return
  }
  target.value = failure.message
}

function clearSession() {
  ++journalRequest
  employee.value = null
  journal.value = null
  projects.value = []
  tasks.value = []
  page.value = 1
  tab.value = 'journal'
  loading.value = false
  message.value = ''
  error.value = ''
  if (dialog.value?.open) dialog.value.close()
}

async function loadCatalogs() {
  const session = employee.value
  const [projectList, taskList] = await Promise.all([api('projects'), api('tasks')])
  if (employee.value !== session) return
  projects.value = projectList
  tasks.value = taskList
}

async function loadJournal() {
  // Ответ от прежнего фильтра не должен заменить данные выбранного периода.
  const request = ++journalRequest
  if (!periodSelected.value) {
    journal.value = null
    loading.value = false
    return
  }

  loading.value = true
  const query = new URLSearchParams({ page: page.value })
  if (filter.value === 'day' && selectedDay.value) query.set('date', selectedDay.value)
  if (filter.value === 'month' && selectedMonth.value) query.set('month', selectedMonth.value)

  try {
    const result = await api('time-entries?' + query)
    if (request !== journalRequest || !employee.value) return
    const availablePage = Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    if (page.value > availablePage) {
      page.value = availablePage
      await loadJournal()
      return
    }

    journal.value = result
  } catch (failure) {
    if (request === journalRequest) {
      journal.value = null
      handleError(failure)
    }
  } finally {
    if (request === journalRequest) loading.value = false
  }
}

async function refresh() {
  await Promise.all([loadCatalogs(), loadJournal()])
}

function changePeriod() {
  error.value = ''
  page.value = 1
  journal.value = null
  loadJournal()
}

function changePage(amount) {
  error.value = ''
  page.value += amount
  loadJournal()
}

function moveDay(amount) {
  const date = new Date(selectedDay.value + 'T12:00:00Z')
  date.setUTCDate(date.getUTCDate() + amount)
  selectedDay.value = date.toISOString().slice(0, 10)
}

function openTab(nextTab) {
  tab.value = nextTab
  error.value = ''
  message.value = ''
}

watch([filter, selectedDay, selectedMonth], () => {
  if (employee.value) changePeriod()
})

onMounted(async () => {
  try {
    employee.value = await api('sessions/current')
    await refresh()
  } catch (failure) {
    if (failure.status !== 401) handleError(failure)
  } finally {
    booting.value = false
  }
})

async function authenticate() {
  busy.value = true
  error.value = ''
  try {
    const { name, login, password } = credentials.value
    if (registering.value) await api('employees', 'POST', { name, login, password })
    employee.value = await api('sessions', 'POST', { login, password })
    credentials.value.password = ''
    await refresh()
  } catch (failure) {
    handleError(failure)
  } finally {
    busy.value = false
  }
}

async function logout() {
  try {
    await api('sessions/current', 'DELETE')
    clearSession()
  } catch (failure) {
    handleError(failure)
  }
}

async function openForm(kind, item = null, removing = false) {
  error.value = ''
  message.value = ''
  formError.value = ''
  modal.value = { kind, item, removing }
  if (kind === 'entry') {
    form.value = item ? { taskId: item.taskId, date: item.date, hours: item.hours, description: item.description }
      : { taskId: '', date: filter.value === 'day' && selectedDay.value ? selectedDay.value : today, hours: '', description: '' }
  } else if (kind === 'project') {
    form.value = item ? { name: item.name, code: item.code, isActive: item.isActive }
      : { name: '', code: '', isActive: true }
  } else {
    form.value = item ? { name: item.name, projectId: item.projectId, isActive: item.isActive }
      : { name: '', projectId: '', isActive: true }
  }
  await nextTick()
  dialog.value.showModal()
}

async function save() {
  const { kind, item, removing } = modal.value
  const path = kinds[kind].path + (item ? '/' + item.id : '')
  formError.value = ''
  let payload = removing ? undefined : form.value
  if (!removing && kind === 'entry') {
    const { hours, ...fields } = form.value
    const input = String(hours).replace(/^0+(?=\d)/, '').replace(/^\./, '0.')
    if (!decimalHours.test(input) || Number(input) <= 0 || Number(input) > 24) {
      formError.value = 'Введите положительное количество часов, не превышающее 24.'
      return
    }

    // Передаём десятичное значение как JSON-число без округления через JavaScript Number.
    payload = JSON.stringify(fields).slice(0, -1) + ',"hours":' + input + '}'
  }

  busy.value = true
  try {
    await api(path, removing ? 'DELETE' : item ? 'PUT' : 'POST', payload)
    dialog.value.close()
    message.value = removing ? 'Запись удалена.' : 'Изменения сохранены.'
    if (removing && kind === 'entry' && rows.value.length === 1 && page.value > 1) page.value--
    await refresh()
  } catch (failure) {
    handleError(failure, dialog.value.open ? formError : error)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div v-if="booting" class="loading-screen" role="status"><span class="brand-icon" aria-hidden="true">◷</span> Загрузка табеля…</div>
  <main v-else-if="!employee" class="auth-layout">
    <section class="auth-cover" aria-label="Табель">
      <div class="brand"><span class="brand-icon" aria-hidden="true">◷</span> Табель</div>
      <div class="auth-copy">
        <h1>Учёт рабочего времени</h1>
        <p>Записывайте часы по задачам и сверяйте итог с дневной нормой.</p>
      </div>
    </section>
    <section class="auth-panel">
      <form class="auth-form" @submit.prevent="authenticate">
        <h2>{{ registering ? 'Создать аккаунт' : 'Войти в табель' }}</h2>
        <p>{{ registering ? 'Заполните данные сотрудника.' : 'Введите логин и пароль сотрудника.' }}</p>
        <label v-if="registering">Имя <input v-model="credentials.name" autocomplete="name" maxlength="100" required></label>
        <label>Логин <input v-model="credentials.login" autocomplete="username" maxlength="32"
          :pattern="registering ? '[A-Za-z0-9][A-Za-z0-9_.\\-]{2,31}' : undefined" required></label>
        <label>Пароль <input v-model="credentials.password" type="password"
          :autocomplete="registering ? 'new-password' : 'current-password'" :minlength="registering ? 10 : undefined" maxlength="128" required></label>
        <p v-if="registering" class="hint">Логин — от 3 латинских букв, цифр или знаков . _ -. Пароль — от 10 символов.</p>
        <p v-if="error" class="notice danger" role="alert">{{ error }}</p>
        <button class="primary" :disabled="busy">{{ registering ? 'Зарегистрироваться' : 'Войти' }}</button>
        <button class="link-button" type="button" :disabled="busy" @click="registering = !registering; error = ''">
          {{ registering ? 'Уже есть аккаунт? Войти' : 'Создать аккаунт сотрудника' }}
        </button>
      </form>
    </section>
  </main>

  <div v-else class="shell">
    <a class="skip-link" href="#workspace">К содержимому</a>
    <aside class="sidebar">
      <div class="brand"><span class="brand-icon" aria-hidden="true">◷</span> Табель</div>
      <nav aria-label="Разделы табеля">
        <button v-for="item in tabs" :key="item.id" :class="{ current: tab === item.id }"
          :aria-current="tab === item.id ? 'page' : undefined" @click="openTab(item.id)">
          <span class="nav-icon" aria-hidden="true">{{ item.icon }}</span>{{ item.name }}
        </button>
      </nav>
      <a class="api-link" href="/swagger/index.html" target="_blank" rel="noopener">Документация API <span aria-hidden="true">↗</span></a>
    </aside>

    <main id="workspace" class="workspace" tabindex="-1">
      <header class="topbar">
        <span class="workspace-label">Личный кабинет</span>
        <div class="profile"><span class="avatar" aria-hidden="true">{{ avatar }}</span><strong>{{ employee.name }}</strong>
          <button type="button" class="link-button" @click="logout">Выйти</button></div>
      </header>

      <div class="content">
        <div class="page-heading">
          <div><h1>{{ heading[0] }}</h1><p>{{ heading[1] }}</p></div>
          <button class="primary" @click="openForm(heading[2])">
            <span aria-hidden="true">＋</span> {{ kinds[heading[2]].newTitle }}
          </button>
        </div>

        <p v-if="error" class="notice danger" role="alert">{{ error }}</p>
        <p v-if="message" class="notice success" role="status">{{ message }}</p>

        <template v-if="tab === 'journal'">
          <div class="toolbar" aria-label="Фильтры журнала">
            <div class="segments" role="group" aria-label="Период журнала">
              <button v-for="item in filters" :key="item.id" :aria-pressed="filter === item.id"
                @click="filter = item.id">{{ item.name }}</button>
            </div>
            <div v-if="filter === 'day'" class="date-control">
              <button type="button" aria-label="Предыдущий день" :disabled="!selectedDay || selectedDay <= '0001-01-01'" @click="moveDay(-1)">‹</button>
              <input v-model="selectedDay" type="date" aria-label="Дата журнала" min="0001-01-01" max="9999-12-31">
              <button type="button" aria-label="Следующий день" :disabled="!selectedDay || selectedDay >= '9999-12-31'" @click="moveDay(1)">›</button>
              <button class="link-button" type="button" :disabled="selectedDay === today" @click="selectedDay = today">Сегодня</button>
            </div>
            <input v-if="filter === 'month'" v-model="selectedMonth" type="month" aria-label="Месяц журнала" min="0001-01" max="9999-12">
          </div>

          <div v-if="journal" class="metrics" :class="{ 'metrics-period': !day }">
            <section class="metric metric-hours" aria-label="Итог по часам">
              <div class="metric-label">{{ day ? 'Часы за день' : 'Часы за период' }}</div>
              <div class="metric-value">
                <strong>{{ formatHours(journal.totalHours) }}</strong>
                <span>{{ day ? 'из ' + formatHours(day.targetHours) + ' ч' : 'ч' }}</span>
              </div>
              <template v-if="day">
                <progress :class="day.status" :value="Math.min(journal.totalHours, day.targetHours)"
                  :max="day.targetHours" aria-label="Выполнение дневной нормы"></progress>
                <span class="badge" :class="day.status"><i></i>{{ statusText[day.status] }}</span>
              </template>
            </section>
            <section class="metric metric-count" aria-label="Количество проводок">
              <span class="metric-label">Проводки за период</span>
              <div class="metric-value"><strong>{{ journal.totalCount }}</strong></div>
              <span v-if="day" class="metric-date">{{ displayDate(day.date) }}</span>
            </section>
          </div>

          <section class="card" :aria-busy="loading">
            <div class="card-heading"><h2>Проводки</h2><span v-if="day">{{ displayDate(day.date) }}</span></div>
            <div v-if="rows.length" class="table-wrap" role="region" aria-label="Таблица проводок" tabindex="0">
              <table>
                <thead><tr><th>Дата</th><th>Задача / проект</th><th>Описание</th><th>Часы</th><th>Действия</th></tr></thead>
                <tbody>
                  <tr v-for="item in rows" :key="item.id">
                    <td class="nowrap"><time :datetime="item.date">{{ displayRowDate(item.date) }}</time></td>
                    <td><strong>{{ item.taskName }}</strong><small>{{ item.projectName }}</small></td>
                    <td class="description">{{ item.description }}</td><td class="hours">{{ formatHours(item.hours) }} ч</td>
                    <td><div class="row-actions">
                      <button @click="openForm('entry', item)">Изменить</button>
                      <button class="delete-link" @click="openForm('entry', item, true)">Удалить</button>
                    </div></td>
                  </tr>
                </tbody>
              </table>
            </div>
            <div v-else class="empty">
              <strong>{{ loading ? 'Загрузка проводок…' : !periodSelected ? 'Выберите дату или месяц' : journal ? 'За этот период проводок нет' : 'Журнал недоступен' }}</strong>
              <button v-if="journal && !loading && activeTasks.length" class="link-button" @click="openForm('entry')">Добавить проводку</button>
              <button v-if="journal && !loading && !activeTasks.length" class="link-button" @click="openTab('tasks')">Перейти к задачам</button>
              <button v-if="periodSelected && !journal && !loading" class="link-button" @click="loadJournal">Повторить запрос</button>
            </div>
            <div v-if="lastPage > 1" class="pagination">
              <button :disabled="page === 1 || loading" @click="changePage(-1)">Назад</button>
              <span>Страница {{ page }} из {{ lastPage }}</span>
              <button :disabled="page === lastPage || loading" @click="changePage(1)">Далее</button>
            </div>
          </section>
        </template>

        <section v-else class="card">
          <div class="card-heading"><h2>{{ heading[0] }}</h2><span>{{ (tab === 'projects' ? projects : tasks).length }}</span></div>
          <div v-if="(tab === 'projects' ? projects : tasks).length" class="table-wrap" role="region" :aria-label="heading[0]" tabindex="0">
            <table>
              <thead><tr><th>Название</th><th>{{ tab === 'projects' ? 'Код' : 'Проект' }}</th><th>Статус</th><th>Действия</th></tr></thead>
              <tbody>
                <tr v-for="item in (tab === 'projects' ? projects : tasks)" :key="item.id">
                  <td><strong>{{ item.name }}</strong></td><td>{{ item.code ?? item.projectName }}</td>
                  <td><span class="badge" :class="item.isActive ? 'met' : 'inactive'"><i></i>{{ item.isActive ? 'Активен' : 'Неактивен' }}</span></td>
                  <td><div class="row-actions">
                    <button @click="openForm(heading[2], item)">Изменить</button>
                    <button class="delete-link" @click="openForm(heading[2], item, true)">Удалить</button>
                  </div></td>
                </tr>
              </tbody>
            </table>
          </div>
          <div v-else class="empty">
            <strong>{{ tab === 'projects' ? 'Проектов пока нет' : 'Задач пока нет' }}</strong>
            <button class="link-button" @click="openForm(heading[2])">{{ kinds[heading[2]].newTitle }}</button>
          </div>
        </section>
      </div>
    </main>
  </div>

  <dialog ref="dialog" aria-labelledby="modal-heading" @cancel="busy && $event.preventDefault()">
    <form v-if="modal" @submit.prevent="save">
      <div class="dialog-heading">
        <h2 id="modal-heading">{{ modal.removing ? 'Подтвердите удаление' : modal.item ? 'Редактирование' : kinds[modal.kind].newTitle }}</h2>
        <button type="button" class="link-button" aria-label="Закрыть" :disabled="busy" @click="dialog.close()">✕</button>
      </div>
      <p v-if="modal.removing">Удалить «{{ modal.item.name ?? modal.item.description }}»?</p>
      <template v-else-if="modal.kind === 'entry'">
        <label>Задача
          <select v-model="form.taskId" required :disabled="modal.item?.taskIsActive === false"
            :autofocus="modal.item?.taskIsActive !== false">
            <option value="" disabled>Выберите задачу</option>
            <option v-if="modal.item?.taskIsActive === false" :value="modal.item.taskId">{{ modal.item.taskName }}</option>
            <optgroup v-for="project in taskGroups" :key="project.id" :label="project.name">
              <option v-for="item in project.tasks" :key="item.id" :value="item.id">{{ item.name }}</option>
            </optgroup>
          </select>
        </label>
        <p v-if="modal.item?.taskIsActive === false" class="hint">Задача неактивна. В этой проводке её нельзя заменить.</p>
        <p v-else-if="!activeTasks.length" class="hint">Добавьте активную задачу в разделе «Задачи».</p>
        <div class="form-grid">
          <label>Дата <input v-model="form.date" type="date" :autofocus="modal.item?.taskIsActive === false" required></label>
          <label>Часы <input :value="form.hours" type="number" step="any" min="0" max="24" placeholder="Например, 2,5"
            @input="form.hours = $event.target.value" required></label>
        </div>
        <label>Описание <input v-model="form.description" maxlength="500" required></label>
      </template>
      <template v-else>
        <label>Название <input v-model="form.name" maxlength="160" required autofocus></label>
        <label v-if="modal.kind === 'project'">Код <input v-model="form.code" maxlength="32"
          pattern="[A-Za-z0-9][A-Za-z0-9_\-]{0,31}" title="Латинские буквы, цифры, дефис или подчёркивание" required></label>
        <label v-else>Проект
          <select v-model="form.projectId" required>
            <option value="" disabled>Выберите проект</option>
            <option v-for="item in projects" :key="item.id" :value="item.id">{{ item.code }} · {{ item.name }}</option>
          </select>
        </label>
        <p v-if="modal.kind === 'task' && !projects.length" class="hint">Сначала добавьте проект в справочник.</p>
        <label class="checkbox"><input v-model="form.isActive" type="checkbox"> Активная запись</label>
      </template>
      <p v-if="formError" class="notice danger" role="alert">{{ formError }}</p>
      <div class="dialog-actions">
        <button type="button" :disabled="busy" :autofocus="modal.removing" @click="dialog.close()">Отмена</button>
        <button :class="modal.removing ? 'destructive' : 'primary'"
          :disabled="busy || (!modal.removing && ((!modal.item && modal.kind === 'entry' && !activeTasks.length) ||
            (modal.kind === 'task' && !projects.length)))">
          {{ modal.removing ? 'Удалить' : 'Сохранить' }}
        </button>
      </div>
    </form>
  </dialog>
</template>
