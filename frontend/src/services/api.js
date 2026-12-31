export const apiBase = (import.meta.env.VITE_API_BASE_URL || '/api').replace(/\/$/, '')

export async function getJson(path, signal) {
  const response = await fetch(apiBase + path, { signal })
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return response.json()
}
