import { getJson } from './api.js'

export function getPublicSettings(signal) {
  return getJson('/settings/public', signal)
}
