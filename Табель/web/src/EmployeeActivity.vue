<script setup>
import { computed, nextTick, ref } from 'vue'
import { calendarValue } from './calendar'

const props = defineProps({ activity: { type: Object, required: true } })
const lastActive = props.activity.days.findLastIndex(day => day.hours > 0)
const index = ref(lastActive >= 0 ? lastActive : props.activity.days.length - 1)
const cells = ref(null)
const selected = computed(() => props.activity.days[index.value])
const formatDate = new Intl.DateTimeFormat('ru-RU', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' })
const formatPeriod = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
const number = new Intl.NumberFormat('ru-RU', { maximumSignificantDigits: 16 })
const period = computed(() => formatPeriod.formatRange(calendarValue(props.activity.start), calendarValue(props.activity.end)))
const levels = [
  { min: 0, label: '0' }, { min: Number.MIN_VALUE, label: '<2' }, { min: 2, label: '2–4' },
  { min: 4, label: '4–6' }, { min: 6, label: '6–8' }, { min: 8, label: '8–10' },
  { min: 10, label: '10–12' }, { min: 12, label: '12+' },
]

function level(hours) {
  return levels.findLastIndex(range => hours >= range.min)
}

function describe(day) {
  return formatDate.format(calendarValue(day.date)) + ' · ' + number.format(day.hours) + ' ч'
}

async function moveFocus(event) {
  const step = { ArrowUp: -1, ArrowDown: 1, ArrowLeft: -7, ArrowRight: 7 }[event.key]
  if (!step) return
  event.preventDefault()
  index.value = Math.max(0, Math.min(props.activity.days.length - 1, index.value + step))
  await nextTick()
  cells.value.children[index.value]?.focus()
}
</script>

<template>
  <div class="activity-panel">
    <p class="hint">{{ period }}</p>
    <div class="activity-totals">
      <span><strong>{{ number.format(activity.totalHours) }}</strong> ч за период</span>
      <span><strong>{{ activity.activeDays }}</strong> дней со списаниями</span>
    </div>
    <div class="activity-calendar">
      <div class="activity-weekdays" aria-hidden="true"><span>Пн</span><span></span><span>Ср</span><span></span><span>Пт</span><span></span><span>Вс</span></div>
      <div ref="cells" class="activity-grid" role="group" aria-label="Часы по дням, перемещение стрелками" @keydown="moveFocus">
        <button v-for="(day, position) in activity.days" :key="day.date" type="button" class="activity-cell"
          :data-level="level(day.hours)" :title="describe(day)" :aria-label="describe(day)"
          :tabindex="position === index ? 0 : -1" :aria-pressed="position === index" @click="index = position"></button>
      </div>
    </div>
    <div class="activity-legend" aria-label="Шкала часов">
      <span v-for="(range, amount) in levels" :key="range.label">
        <i :data-level="amount" aria-hidden="true"></i>{{ range.label }}
      </span>
      <span>ч</span>
    </div>
    <p class="activity-detail" role="status">{{ describe(selected) }}</p>
  </div>
</template>
