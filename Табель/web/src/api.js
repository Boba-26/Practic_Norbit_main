export class ApiError extends Error {
  constructor(status, problem) {
    super(Object.values(problem.errors ?? {}).flat().join(' ') ||
      [problem.title, problem.detail].filter(Boolean).join(' ') ||
      'Не удалось выполнить запрос (' + status + ').')
    this.status = status
  }
}

export async function api(path, method = 'GET', body) {
  const multipart = body instanceof FormData
  const response = await fetch('/api/v1/' + path, {
    method,
    headers: body === undefined || multipart ? undefined : { 'Content-Type': 'application/json' },
    body: typeof body === 'string' || body === undefined || multipart ? body : JSON.stringify(body),
    cache: 'no-store',
  })

  if (!response.ok) {
    throw new ApiError(response.status, await response.json().catch(() => ({})))
  }
  if (response.status === 204) return undefined

  if (path === 'time-entries' || path.startsWith('time-entries?') || path.startsWith('time-entries/')) {
    // В браузерах с поддержкой исходного JSON-токена часы остаются точными при повторном редактировании.
    return JSON.parse(await response.text(), (key, value, context) =>
      key === 'hours' && typeof value === 'number' ? (context?.source ?? value) : value)
  }

  return response.json()
}
