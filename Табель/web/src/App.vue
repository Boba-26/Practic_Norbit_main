<script setup>
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { api } from './api'
import { shiftCalendarDate } from './calendar'
import WeekLedger from './WeekLedger.vue'
import EmployeeActivity from './EmployeeActivity.vue'

function calendarDate() {
  const local = new Date()
  const adjusted = new Date(local.getTime() - local.getTimezoneOffset() * 60_000)
  return adjusted.toISOString().slice(0, 10)
}

const today = calendarDate()
const employee = ref(null)
const booting = ref(true)
const credentials = ref({ login: '', password: '' })
const tab = ref('journal')
const filter = ref('day')
const selectedDay = ref(today)
const selectedMonth = ref(today.slice(0, 7))
const page = ref(1)
const projects = ref([])
const tasks = ref([])
const employees = ref([])
const employeeFilter = ref('active')
const activeEmployees = computed(() => employees.value.filter(person => person.isEnabled))
const employeeRows = computed(() => employees.value.filter(person => person.isEnabled === (employeeFilter.value === 'active')))
const showDemoPasswords = computed(() => employeeRows.value.some(person => person.demoPassword))
const activity = ref(null)
const activityLoading = ref(false)
const entryFiles = ref([])
const savedCredentials = ref(null)
const attachments = ref(null)
const taskFilter = ref('active')
const journal = ref(null)
const week = ref(null)
const weekLoading = ref(false)
const weekFailed = ref(false)
const loading = ref(false)
const busy = ref(false)
const message = ref('')
const error = ref('')
const dialog = ref(null)
const modal = ref(null)
const formError = ref('')
const form = ref({})
let journalRequest = 0
let weekRequest = 0

const tabs = [
  { id: 'journal', name: 'Журнал', icon: '◷' },
  { id: 'projects', name: 'Проекты', icon: '▤' },
  { id: 'tasks', name: 'Задачи', icon: '☷' },
]
const isAdministrator = computed(() => ['owner', 'administrator'].includes(employee.value?.role))
const isOwner = computed(() => employee.value?.role === 'owner')
const navigation = computed(() => isAdministrator.value
  ? [...tabs, { id: 'employees', name: 'Сотрудники', icon: '♙' }] : tabs)
const roleLabels = { owner: 'Главный администратор', administrator: 'Администратор', employee: 'Сотрудник' }
const visibleTasks = computed(() => tasks.value.filter(task => {
  if (taskFilter.value === 'mine') return task.assignedEmployeeId === employee.value?.id
  if (taskFilter.value === 'submitted') return task.workflowState === 'submitted'
  if (taskFilter.value === 'inactive') return !task.isActive
  return task.isActive
}))
const catalogRows = computed(() => tab.value === 'projects' ? projects.value : visibleTasks.value)
const filters = [
  { id: 'day', name: 'День' }, { id: 'month', name: 'Месяц' }, { id: 'all', name: 'Всё время' },
]
const statusText = { below: 'Ниже нормы', met: 'Норма выполнена', above: 'Выше нормы' }
const kinds = {
  entry: { path: 'time-entries', title: 'Проводка', newTitle: 'Записать время' },
  project: { path: 'projects', title: 'Проект', newTitle: 'Добавить проект' },
  task: { path: 'tasks', title: 'Задача', newTitle: 'Добавить задачу' },
  employee: { path: 'employees', newTitle: 'Добавить сотрудника' },
  password: { path: 'employees', newTitle: 'Назначить новый пароль' },
  profile: { path: 'sessions/current/profile', newTitle: 'Мой профиль' },
}
const avatars = [
  { id: 'initials', label: 'Инициалы', symbol: '' },
  { id: 'star', label: 'Звезда', symbol: '✦' },
  { id: 'moon', label: 'Луна', symbol: '☾' },
  { id: 'leaf', label: 'Лист', symbol: '❋' },
  { id: 'wave', label: 'Волна', symbol: '≋' },
  { id: 'mountain', label: 'Горы', symbol: '◬' },
]
const modalTitle = computed(() => {
  const current = modal.value
  if (!current) return ''
  if (current.kind === 'activity') return 'Активность · ' + current.item.name
  if (current.kind === 'attachments') return 'Вложения проводки'
  if (savedCredentials.value) return 'Учётные данные сотрудника'
  if (current.kind === 'password') return kinds.password.newTitle
  if (current.removing) return current.kind === 'employee' ? 'Убрать сотрудника' : 'Подтвердите удаление'
  if (current.repeating) return 'Повторить проводку'
  return current.item ? 'Редактирование' : kinds[current.kind].newTitle
})
const dateForNewEntry = computed(() => filter.value === 'day' && selectedDay.value ? selectedDay.value : today)
const decimalHours = /^(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$/
const projectsById = computed(() => new Map(projects.value.map(project => [project.id, project])))
const activeTasks = computed(() => tasks.value.filter(item => item.isActive))
const taskGroups = computed(() => projects.value.map(project => ({
  ...project,
  tasks: activeTasks.value.filter(task => task.projectId === project.id),
})).filter(project => project.tasks.length))
const periodSelected = computed(() => filter.value === 'all' ||
  Boolean(filter.value === 'day' ? selectedDay.value : selectedMonth.value))
const day = computed(() => journal.value?.day)
function initials(name) {
  return name.trim().split(/\s+/).slice(0, 2).map(word => word[0].toUpperCase()).join('')
}
function avatarFor(person) {
  return avatars.find(option => option.id === person.avatar)?.symbol || initials(person.name)
}
const rows = computed(() => journal.value?.items ?? [])
const lastPage = computed(() => Math.max(1, Math.ceil((journal.value?.totalCount ?? 0) / (journal.value?.pageSize ?? 25))))
const formatHours = new Intl.NumberFormat('ru-RU', { maximumSignificantDigits: 16 }).format
const formatDay = new Intl.DateTimeFormat('ru-RU', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
const displayDate = value => formatDay.format(new Date(value + 'T12:00:00'))
const formatRowDate = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'short', year: 'numeric' })
const displayRowDate = value => formatRowDate.format(new Date(value + 'T12:00:00'))

const heading = computed(() => {
  if (tab.value === 'employees') return ['Сотрудники', 'Аккаунты, права доступа и активность', 'employee']
  if (tab.value === 'projects') return ['Проекты', 'Справочник проектов компании', 'project']
  if (tab.value === 'tasks') return ['Задачи', 'Справочник задач по проектам', 'task']
  return ['Журнал времени', '', 'entry']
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
  ++weekRequest
  employee.value = null
  journal.value = null
  week.value = null
  weekLoading.value = false
  weekFailed.value = false
  projects.value = []
  tasks.value = []
  employees.value = []
  employeeFilter.value = 'active'
  taskFilter.value = 'active'
  page.value = 1
  tab.value = 'journal'
  loading.value = false
  message.value = ''
  error.value = ''
  if (dialog.value?.open) dialog.value.close()
}

async function loadCatalogs() {
  let session = employee.value
  if (!session) return
  const profile = await api('sessions/current')
  if (employee.value !== session) return
  if (profile.role !== session.role || profile.name !== session.name || profile.avatar !== session.avatar) {
    employee.value = session = profile
    if (!isAdministrator.value) {
      employees.value = []
      if (tab.value === 'employees') tab.value = 'journal'
      if (taskFilter.value === 'submitted') taskFilter.value = 'active'
    }
  }
  const [projectList, taskList, employeeList] = await Promise.all([
    api('projects'), api('tasks'), isAdministrator.value ? api('employees') : [],
  ])
  if (employee.value !== session) return
  projects.value = projectList
  tasks.value = taskList
  employees.value = employeeList
}

async function performAction(path, text, body) {
  busy.value = true
  error.value = ''
  message.value = ''
  try {
    await api(path, 'PUT', body)
    await refresh()
    message.value = text
  } catch (failure) {
    handleError(failure)
    if (failure.status === 403 && employee.value) {
      await loadCatalogs().catch(nextFailure => handleError(nextFailure))
    }
  } finally {
    busy.value = false
  }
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

async function loadWeek() {
  const request = ++weekRequest
  const anchor = selectedDay.value
  weekFailed.value = false
  const inLoadedWeek = week.value && anchor >= week.value.start && anchor <= week.value.end
  if (filter.value !== 'day' || !anchor) {
    week.value = null
    weekLoading.value = false
    return
  }
  if (!inLoadedWeek) week.value = null
  weekLoading.value = true
  try {
    const result = await api('time-entries/week?' + new URLSearchParams({ date: anchor }))
    if (request === weekRequest && employee.value) week.value = result
  } catch (failure) {
    if (request !== weekRequest) return
    if (failure.status === 401) handleError(failure)
    else {
      week.value = null
      weekFailed.value = true
    }
  } finally {
    if (request === weekRequest) weekLoading.value = false
  }
}

async function refresh() {
  await Promise.all([loadCatalogs(), loadJournal(), loadWeek()])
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
  const next = shiftCalendarDate(selectedDay.value, amount)
  if (next) selectedDay.value = next
}

function openTab(nextTab) {
  tab.value = nextTab
  error.value = ''
  message.value = ''
}

watch([filter, selectedDay, selectedMonth], () => {
  if (employee.value) {
    changePeriod()
    loadWeek()
  }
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
    const { login, password } = credentials.value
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

async function openForm(kind, item = null, removing = false, repeatSource = null) {
  error.value = ''
  message.value = ''
  formError.value = ''
  modal.value = { kind, item, removing, repeating: Boolean(repeatSource) }
  if (kind === 'entry') {
    entryFiles.value = []
    const source = item ?? repeatSource
    form.value = {
      taskId: source?.taskId ?? '',
      date: item?.date ?? dateForNewEntry.value,
      hours: source?.hours ?? '',
      description: source?.description ?? '',
    }
  } else if (kind === 'project') {
    form.value = item ? { name: item.name, code: item.code, isActive: item.isActive }
      : { name: '', code: '', isActive: true }
  } else if (kind === 'task') {
    form.value = item ? { name: item.name, projectId: item.projectId, isActive: item.isActive,
      assignedEmployeeId: item.assignedEmployeeId }
      : { name: '', projectId: '', isActive: true, assignedEmployeeId: null }
  } else if (kind === 'employee') {
    form.value = { login: '', password: '' }
  } else if (kind === 'password') {
    form.value = { password: '' }
  } else if (kind === 'profile') {
    form.value = { name: employee.value.name, avatar: employee.value.avatar || 'initials' }
  }
  await nextTick()
  dialog.value.showModal()
}

async function openActivity(person) {
  formError.value = ''
  activity.value = null
  activityLoading.value = true
  modal.value = { kind: 'activity', item: person }
  const opened = modal.value
  await nextTick()
  dialog.value.showModal()
  try {
    const result = await api('employees/' + person.id + '/activity?' + new URLSearchParams({ date: today }))
    if (modal.value === opened) activity.value = result
  } catch (failure) {
    if (modal.value === opened) handleError(failure, formError)
  } finally {
    if (modal.value === opened) activityLoading.value = false
  }
}

function canManageCredentials(person) {
  return person.isEnabled && person.id !== employee.value?.id &&
    (person.role === 'employee' || (isOwner.value && person.role === 'administrator'))
}

async function openAttachments(item) {
  formError.value = ''
  attachments.value = null
  modal.value = { kind: 'attachments', item }
  const opened = modal.value
  await nextTick()
  dialog.value.showModal()
  try {
    const files = await api('time-entries/' + item.id + '/attachments')
    if (modal.value === opened) attachments.value = files
  } catch (failure) {
    if (modal.value === opened) handleError(failure, formError)
  }
}

function closeForm() {
  form.value = {}
  entryFiles.value = []
  savedCredentials.value = null
  modal.value = null
}

async function save() {
  if (savedCredentials.value || !modal.value) return
  const { kind, item, removing } = modal.value
  let path = kinds[kind].path + (item ? '/' + item.id : '')
  if (kind === 'password') path += '/password'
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
    if (!item && entryFiles.value.length) {
      if (entryFiles.value.length > 3 || entryFiles.value.some(file => !file.size || file.size > 5 * 1024 * 1024)) {
        formError.value = 'Можно прикрепить до трёх непустых файлов, до 5 МиБ каждый.'
        return
      }
      const multipart = new FormData()
      multipart.append('entry', payload)
      entryFiles.value.forEach(file => multipart.append('files', file))
      payload = multipart
      path += '/with-attachments'
    }
  }

  busy.value = true
  try {
    const method = removing ? 'DELETE' : (item || kind === 'profile') ? 'PUT' : 'POST'
    const result = await api(path, method, payload)
    if (kind === 'profile') employee.value = result
    if (!removing && (kind === 'employee' || kind === 'password')) {
      savedCredentials.value = { login: result?.login ?? item.login, password: payload.password }
      form.value = {}
      await refresh()
      return
    }
    dialog.value.close()
    message.value = removing ? (kind === 'employee' ? 'Доступ сотрудника закрыт.' : 'Запись удалена.')
      : kind === 'employee' ? 'Аккаунт создан. Передайте сотруднику логин и пароль.' : 'Изменения сохранены.'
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
        <h1>Журнал<br>рабочего времени</h1>
        <p>Проекты, задачи и учёт часов по дням.</p>
      </div>
      <div class="auth-ledger" aria-hidden="true"><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
    </section>
    <section class="auth-panel">
      <form class="auth-form" @submit.prevent="authenticate">
        <h2>Войти в табель</h2>
        <p>Введите логин и пароль, выданные администратором.</p>
        <label>Логин <input v-model="credentials.login" autocomplete="username" maxlength="32" required></label>
        <label>Пароль <input v-model="credentials.password" type="password" autocomplete="current-password" maxlength="128" required></label>
        <p v-if="error" class="notice danger" role="alert">{{ error }}</p>
        <button class="primary" :disabled="busy">Войти</button>
      </form>
    </section>
  </main>

  <div v-else class="shell">
    <a class="skip-link" href="#workspace">К содержимому</a>
    <header class="masthead">
      <div class="brand"><span class="brand-icon" aria-hidden="true">◷</span> Табель</div>
      <nav aria-label="Разделы табеля">
        <button v-for="item in navigation" :key="item.id" :class="{ current: tab === item.id }"
          :aria-current="tab === item.id ? 'page' : undefined" @click="openTab(item.id)">
          <span class="nav-icon" aria-hidden="true">{{ item.icon }}</span>{{ item.name }}
        </button>
      </nav>
      <div class="profile"><button type="button" class="profile-button" aria-label="Мой профиль" @click="openForm('profile')">
        <span class="avatar" :data-avatar="employee.avatar" aria-hidden="true">{{ avatarFor(employee) }}</span><span class="profile-identity">
          <strong>{{ employee.name }}</strong><small>{{ roleLabels[employee.role] }}</small></span></button>
        <button type="button" class="link-button" @click="logout">Выйти</button></div>
    </header>

    <main id="workspace" class="workspace" tabindex="-1">
      <div class="content">
        <div class="page-heading">
          <div><h1>{{ heading[0] }}</h1><p v-if="heading[1]">{{ heading[1] }}</p></div>
          <button v-if="tab === 'journal' || (isAdministrator && heading[2])" class="primary" @click="openForm(heading[2])">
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

          <WeekLedger v-if="filter === 'day' && selectedDay" :week="week" :selected="selectedDay" :today="today"
            :loading="weekLoading" :failed="weekFailed" @select="selectedDay = $event" @move="moveDay" @retry="loadWeek" />

          <section class="card" :aria-busy="loading">
            <header class="card-heading"><div><h2>Проводки</h2><p v-if="day" class="period-caption">{{ displayDate(day.date) }}</p></div>
              <div v-if="journal" class="journal-summary" aria-label="Итог по часам">
                <span class="summary-count">Проводок: {{ journal.totalCount }}</span>
                <span class="summary-hours"><strong>{{ formatHours(journal.totalHours) }}</strong>
                  {{ day ? 'из ' + formatHours(day.targetHours) + ' ч' : 'ч' }}</span>
                <span v-if="day" class="badge" :class="day.status"><i></i>{{ statusText[day.status] }}</span>
              </div>
            </header>
            <div v-if="rows.length" class="table-wrap">
              <table class="entry-table" role="table" aria-label="Проводки за выбранный период">
                <thead><tr><th scope="col">Дата</th><th scope="col">Проект и задача</th><th scope="col">Описание</th><th scope="col">Часы</th><th scope="col">Действия</th></tr></thead>
                <tbody role="rowgroup">
                  <tr v-for="item in rows" :key="item.id" role="row">
                    <td class="entry-date nowrap" role="cell"><time :datetime="item.date">{{ displayRowDate(item.date) }}</time></td>
                    <td class="entry-task" role="cell">
                      <small><span v-if="projectsById.get(item.projectId)?.code" class="project-key">{{ projectsById.get(item.projectId).code }}</span>{{ item.projectName }}</small>
                      <strong>{{ item.taskName }}</strong>
                    </td>
                    <td class="description" role="cell">{{ item.description }}</td><td class="hours" role="cell">{{ formatHours(item.hours) }} ч</td>
                    <td class="entry-actions" role="cell"><div class="row-actions">
                      <button v-if="item.attachmentCount" @click="openAttachments(item)">Файлы ({{ item.attachmentCount }})</button>
                      <button v-if="item.taskIsActive" @click="openForm('entry', null, false, item)">Повторить</button>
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

        <section v-else-if="tab === 'employees'" class="card">
          <div class="card-heading"><h2>Права доступа</h2><span>{{ employeeRows.length }}</span></div>
          <div class="catalog-filter">
            <label>Показать сотрудников
              <select v-model="employeeFilter"><option value="active">С доступом</option><option value="disabled">Без доступа</option></select>
            </label>
          </div>
          <div class="table-wrap" role="region" aria-label="Список сотрудников" tabindex="0">
            <table>
              <thead><tr><th>Сотрудник</th><th>Логин</th><th v-if="showDemoPasswords">Демо-пароль</th><th>Роль</th><th>Действия</th></tr></thead>
              <tbody>
                <tr v-for="person in employeeRows" :key="person.id">
                  <td><div class="directory-person">
                    <span class="avatar" :data-avatar="person.avatar" aria-hidden="true">{{ avatarFor(person) }}</span>
                    <strong>{{ person.name }}</strong>
                  </div></td><td>{{ person.login }}</td>
                  <td v-if="showDemoPasswords"><code v-if="person.demoPassword">{{ person.demoPassword }}</code><span v-else>—</span></td>
                  <td><span class="badge" :class="!person.isEnabled || person.role === 'employee' ? 'inactive' : 'met'">
                    {{ person.isEnabled ? roleLabels[person.role] : 'Доступ закрыт' }}
                  </span></td>
                  <td><div class="row-actions">
                    <button @click="openActivity(person)">Активность</button>
                    <span v-if="person.role === 'owner'" class="hint">Роль защищена</span>
                    <button v-else-if="person.isEnabled && person.role === 'employee'" :disabled="busy"
                      @click="performAction('employees/' + person.id + '/administrator', 'Права администратора выданы.', { isAdministrator: true })">Сделать администратором</button>
                    <button v-else-if="person.isEnabled && isOwner" class="delete-link" :disabled="busy"
                      @click="performAction('employees/' + person.id + '/administrator', 'Права администратора отозваны.', { isAdministrator: false })">Снять права</button>
                    <button v-if="canManageCredentials(person)" :disabled="busy" @click="openForm('password', person)">Назначить пароль</button>
                    <button v-if="canManageCredentials(person)"
                      class="delete-link" :disabled="busy" @click="openForm('employee', person, true)">Убрать</button>
                  </div></td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>

        <section v-else class="card">
          <div class="card-heading"><h2>{{ heading[0] }}</h2><span>{{ catalogRows.length }}</span></div>
          <div v-if="tab === 'tasks'" class="catalog-filter">
            <label>Показать задачи
              <select v-model="taskFilter"><option value="active">Активные</option><option value="mine">Мои задачи</option>
                <option v-if="isAdministrator" value="submitted">На приёмке</option><option value="inactive">Неактивные</option></select>
            </label>
          </div>
          <div v-if="catalogRows.length" class="table-wrap" role="region" :aria-label="heading[0]" tabindex="0">
            <table>
              <thead><tr><th>Название</th><th>{{ tab === 'projects' ? 'Код' : 'Проект' }}</th><th>Статус</th><th>Действия</th></tr></thead>
              <tbody>
                  <tr v-for="item in catalogRows" :key="item.id">
                  <td><strong>{{ item.name }}</strong><small v-if="tab === 'tasks'">{{ item.assignedEmployeeName ?? 'Без исполнителя' }}</small></td>
                  <td><span v-if="item.code || projectsById.get(item.projectId)?.code" class="project-key">{{ item.code ?? projectsById.get(item.projectId).code }}</span>{{ item.projectName }}</td>
                  <td><span class="badge" :class="item.workflowState === 'submitted' ? 'below' : item.isActive || item.workflowState === 'accepted' ? 'met' : 'inactive'">
                    <i></i>{{ item.workflowState === 'accepted' ? 'Принята' : !item.isActive ? 'Неактивно' :
                      item.workflowState === 'submitted' ? 'На приёмке' : tab === 'tasks' ? 'В работе' : 'Активен' }}
                  </span></td>
                  <td><div class="row-actions">
                    <button v-if="tab === 'tasks' && item.isActive && item.workflowState === 'open' && item.assignedEmployeeId === employee.id" :disabled="busy"
                      @click="performAction('tasks/' + item.id + '/submission', 'Задача передана на приёмку.')">На приёмку</button>
                    <button v-if="isAdministrator && item.workflowState === 'submitted'" :disabled="busy"
                      @click="performAction('tasks/' + item.id + '/acceptance', 'Задача принята и перемещена в неактивные.')">Принять</button>
                    <button v-if="isAdministrator && tab === 'tasks' && item.isActive" :disabled="busy"
                      @click="performAction('tasks/' + item.id, 'Задача перемещена в неактивные.', {
                        name: item.name, projectId: item.projectId, assignedEmployeeId: item.assignedEmployeeId, isActive: false,
                      })">Убрать из активных</button>
                    <button v-if="isAdministrator" @click="openForm(heading[2], item)">Изменить</button>
                    <button v-if="isAdministrator" class="delete-link" @click="openForm(heading[2], item, true)">Удалить</button>
                  </div></td>
                </tr>
              </tbody>
            </table>
          </div>
          <div v-else class="empty">
            <strong>{{ tab === 'projects' ? 'Проектов пока нет' : 'В этом списке пока нет задач' }}</strong>
            <button v-if="isAdministrator" class="link-button" @click="openForm(heading[2])">{{ kinds[heading[2]].newTitle }}</button>
          </div>
        </section>
      </div>
      <footer class="workspace-footer"><a class="api-link" href="/swagger/index.html" target="_blank" rel="noopener">Документация API <span aria-hidden="true">↗</span></a></footer>
    </main>
  </div>

  <dialog ref="dialog" :class="{ 'activity-dialog': modal?.kind === 'activity' }" aria-labelledby="modal-heading"
    @cancel="busy && $event.preventDefault()" @close="closeForm">
    <form v-if="modal" @submit.prevent="save">
      <div class="dialog-heading">
        <h2 id="modal-heading">{{ modalTitle }}</h2>
        <button type="button" class="link-button" aria-label="Закрыть" :disabled="busy" @click="dialog.close()">✕</button>
      </div>
      <template v-if="savedCredentials">
        <p>Передайте эти данные сотруднику. Пароль показан до закрытия окна.</p>
        <label>Логин <input :value="savedCredentials.login" readonly></label>
        <label>Пароль <input :value="savedCredentials.password" readonly autocomplete="off"></label>
        <div class="dialog-actions"><button type="button" class="primary" :disabled="busy" @click="dialog.close()">Готово</button></div>
      </template>
      <template v-else-if="modal.kind === 'attachments'">
        <p v-if="!attachments && !formError" role="status">Загружаем файлы…</p>
        <ul v-else-if="attachments?.length" class="file-list">
          <li v-for="file in attachments" :key="file.id">
            <a :href="'/api/v1/time-entries/' + modal.item.id + '/attachments/' + file.id" download>{{ file.name }}</a>
            <span class="hint">{{ formatHours(file.size / 1024) }} КиБ</span>
          </li>
        </ul>
        <p v-else-if="attachments">У этой проводки нет вложений.</p>
      </template>
      <template v-else-if="modal.kind === 'activity'">
        <p v-if="activityLoading" role="status">Загружаем активность…</p>
        <EmployeeActivity v-else-if="activity" :activity="activity" />
      </template>
      <p v-else-if="modal.removing && modal.kind === 'employee'">
        Закрыть доступ сотруднику «{{ modal.item.name }}»? Текущие сессии завершатся, а списанные часы останутся в истории.
      </p>
      <p v-else-if="modal.removing">Удалить «{{ modal.item.name ?? modal.item.description }}»?</p>
      <template v-else-if="modal.kind === 'employee'">
        <label>Логин <input v-model="form.login" pattern="[A-Za-z0-9][A-Za-z0-9_.\-]{2,31}" maxlength="32"
          autocomplete="off" title="От 3 символов. Латинские буквы, цифры и знаки . _ -" required autofocus></label>
        <label>Пароль <input v-model="form.password" type="password" minlength="10" maxlength="128"
          autocomplete="new-password" required></label>
        <p class="hint">Пароль — от 10 символов. Имя и аватар сотрудник выберет после входа.</p>
      </template>
      <template v-else-if="modal.kind === 'password'">
        <p>Аккаунт <strong>{{ modal.item.login }}</strong>. После назначения пароля прежние сеансы завершатся.</p>
        <label>Новый пароль <input v-model="form.password" type="password" minlength="10" maxlength="128"
          autocomplete="new-password" required autofocus></label>
      </template>
      <template v-else-if="modal.kind === 'profile'">
        <label>Имя <input v-model="form.name" maxlength="100" required autofocus></label>
        <fieldset class="avatar-picker">
          <legend>Аватар</legend>
          <label v-for="option in avatars" :key="option.id">
            <input v-model="form.avatar" type="radio" name="avatar" :value="option.id">
            <span class="avatar" :data-avatar="option.id" aria-hidden="true">{{ option.symbol || initials(form.name || employee.name) }}</span>
            {{ option.label }}
          </label>
        </fieldset>
      </template>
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
        <label v-if="!modal.item">Вложения
          <input type="file" multiple @change="entryFiles = Array.from($event.target.files)">
          <span class="hint">До трёх файлов, до 5 МиБ каждый.</span>
        </label>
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
        <label v-if="modal.kind === 'task'">Исполнитель
          <select v-model="form.assignedEmployeeId">
            <option :value="null">Без исполнителя</option>
            <option v-if="modal.item?.assignedEmployeeId && !activeEmployees.some(person => person.id === modal.item.assignedEmployeeId)"
              :value="modal.item.assignedEmployeeId">{{ modal.item.assignedEmployeeName }} · без доступа</option>
            <option v-for="person in activeEmployees" :key="person.id" :value="person.id">{{ person.name }} · {{ person.login }}</option>
          </select>
        </label>
        <p v-if="modal.kind === 'task' && !projects.length" class="hint">Сначала добавьте проект в справочник.</p>
        <label class="checkbox"><input v-model="form.isActive" type="checkbox"> Активная запись</label>
      </template>
      <p v-if="formError" class="notice danger" role="alert">{{ formError }}</p>
      <div v-if="!savedCredentials && modal.kind !== 'activity' && modal.kind !== 'attachments'" class="dialog-actions">
        <button type="button" :disabled="busy" :autofocus="modal.removing" @click="dialog.close()">Отмена</button>
        <button :class="modal.removing ? 'destructive' : 'primary'"
          :disabled="busy || (!modal.removing && ((!modal.item && modal.kind === 'entry' && !activeTasks.length) ||
            (modal.kind === 'task' && !projects.length)))">
          {{ modal.removing ? (modal.kind === 'employee' ? 'Закрыть доступ' : 'Удалить') : 'Сохранить' }}
        </button>
      </div>
    </form>
  </dialog>
</template>
