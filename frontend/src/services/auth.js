import { apiBase } from './api.js'

const errors = {
  INVALID_CREDENTIALS: 'Tên đăng nhập, email hoặc mật khẩu chưa đúng.',
  ACCOUNT_LOCKED: 'Tài khoản đang bị khóa. Vui lòng liên hệ khách sạn.',
  INVALID_LINK: 'Liên kết không hợp lệ hoặc đã hết hạn.',
  USER_NAME_EXISTS: 'Tên đăng nhập đã được sử dụng.',
  INVALID_PASSWORD: 'Mật khẩu cần ít nhất 12 ký tự, gồm chữ hoa, chữ thường và số.',
  INVALID_GOOGLE_TOKEN: 'Phiên Google không hợp lệ. Vui lòng thử lại.',
  GOOGLE_LOGIN_FAILED: 'Không thể đăng nhập bằng Google.',
}

export async function postAuth(action, fields) {
  const response = await fetch(`${apiBase}/auth/${action}`, {
    method: 'POST',
    credentials: 'include',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(fields),
  })
  const data = await response.json().catch(() => null)
  if (response.status === 429) throw new Error('Quá nhiều yêu cầu. Vui lòng thử lại sau.')
  if (!response.ok) throw new Error(errors[data?.code] || 'Không thể xử lý yêu cầu. Vui lòng thử lại.')
  return data
}

export async function getProfile(accessToken) {
  const response = await fetch(`${apiBase}/auth/me`, {
    headers: { Authorization: `Bearer ${accessToken}` },
  })
  if (!response.ok) throw new Error('Không thể tải thông tin tài khoản.')
  return response.json()
}
