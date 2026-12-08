export class ApiError extends Error {
  constructor(status, problem) {
    super(Object.values(problem.errors ?? {}).flat().join(' ') ||
      [problem.title, problem.detail].filter(Boolean).join(' ') ||
      'Не удалось выполнить запрос (' + status + ').')
    this.status = status
  }
}

export async function api(path, method = 'GET', body) {
  const response = await fetch('/api/v1/' + path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    cache: 'no-store',
  })

  if (!response.ok) {
    throw new ApiError(response.status, await response.json().catch(() => ({})))
  }
  return response.status === 204 ? undefined : response.json()
}
