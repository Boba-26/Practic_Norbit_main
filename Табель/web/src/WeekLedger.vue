<script setup>
import { computed } from 'vue'
import { calendarValue as date, shiftCalendarDate } from './calendar'

const props = defineProps({
  week: Object,
  selected: String,
  today: String,
  loading: Boolean,
  failed: Boolean,
})
defineEmits(['select', 'move', 'retry'])

const label = new Intl.DateTimeFormat('ru-RU', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' })
const shortWeekday = new Intl.DateTimeFormat('ru-RU', { weekday: 'short', timeZone: 'UTC' })
const shortDate = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'long', timeZone: 'UTC' })
const number = new Intl.NumberFormat('ru-RU', { maximumSignificantDigits: 16 })
const containingMonday = computed(() => {
  const value = date(props.selected)
  return shiftCalendarDate(props.selected, -((value.getUTCDay() + 6) % 7))
})
const containingSunday = computed(() => shiftCalendarDate(containingMonday.value, 6))
const range = computed(() => {
  const start = props.week?.start ?? containingMonday.value
  const end = props.week?.end ?? containingSunday.value
  if (!start || !end) return ''
  return (start.slice(0, 7) === end.slice(0, 7) ? date(start).getUTCDate() : shortDate.format(date(start))) + '–' + shortDate.format(date(end))
})
const statuses = { below: 'Ниже нормы', met: 'Норма выполнена', above: 'Выше нормы' }
const visibleStatus = item => item.date > props.today && Number(item.hours) === 0 ? 'upcoming' : item.status
const statusLabel = item => visibleStatus(item) === 'upcoming' ? 'Нет записей' : statuses[item.status]
const dayLabel = item => `${label.format(date(item.date))}, ${number.format(item.hours)} ч, ${statusLabel(item)}`
</script>

<template>
  <section class="week-ledger" aria-labelledby="week-heading" :aria-busy="loading">
    <header class="week-heading">
      <div>
        <h2 id="week-heading">Рабочая неделя</h2>
        <p v-if="range">{{ range }}</p>
      </div>
      <div class="week-actions" aria-label="Навигация по неделям">
        <button type="button" aria-label="Предыдущая неделя" :disabled="!shiftCalendarDate(selected, -7)" @click="$emit('move', -7)">‹</button>
        <button type="button" aria-label="Следующая неделя" :disabled="!shiftCalendarDate(selected, 7)" @click="$emit('move', 7)">›</button>
      </div>
    </header>
    <div v-if="week" class="week-days">
      <button v-for="item in week.days" :key="item.date" type="button" class="week-day"
        :aria-label="dayLabel(item)" :aria-pressed="item.date === selected"
        :aria-current="item.date === today ? 'date' : undefined"
        @click="$emit('select', item.date)">
        <span class="week-weekday">{{ shortWeekday.format(date(item.date)) }}</span>
        <strong>{{ date(item.date).getUTCDate() }}</strong>
        <span class="week-hours"><i :class="visibleStatus(item)" aria-hidden="true"></i>{{ number.format(item.hours) }}<span> ч</span></span>
      </button>
    </div>
    <div v-else class="week-placeholder">
      <p v-if="failed">Не удалось загрузить неделю. Журнал выбранного дня по-прежнему доступен.</p>
      <p v-else role="status">Загружаем неделю…</p>
      <button v-if="failed" class="link-button" type="button" @click="$emit('retry')">Загрузить неделю снова</button>
    </div>
  </section>
</template>
