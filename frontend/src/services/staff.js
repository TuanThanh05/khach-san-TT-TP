import { apiBase } from './api.js'

const messages = {
  EMAIL_EXISTS: 'Email này đã được sử dụng.',
  MANAGER_EXISTS: 'Đã có quản lý đang hoạt động.',
  MUST_LOCK_FIRST: 'Nhân viên đã phát sinh hoạt động nghiệp vụ. Hãy khóa tài khoản trước khi xóa.',
  ACCOUNT_NOT_FOUND: 'Không tìm thấy tài khoản. Hãy làm mới danh sách.',
  STAFF_NOT_FOUND: 'Không tìm thấy nhân viên. Hãy làm mới danh sách.',
  WRONG_PASSWORD: 'Mật khẩu xác nhận chưa đúng.',
  TOO_MANY_WRONG_PASSWORDS: 'Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau.',
  ALREADY_LOCKED: 'Tài khoản đã bị khóa. Hãy làm mới danh sách.',
  NOT_LOCKED: 'Tài khoản đang hoạt động. Hãy làm mới danh sách.',
  DELETE_FAILED: 'Không thể xóa tài khoản này.',
}

async function request(token, path, method = 'GET', body, signal) {
  const headers = { Authorization: 'Bearer ' + token }
  if (body) headers['Content-Type'] = 'application/json'
  const response = await fetch(apiBase + path, { method, headers, body: JSON.stringify(body), signal })
  if (response.status === 204) return
  const result = await response.json().catch(() => null)
  if (response.status === 401) throw new Error('Phiên đã hết hạn. Hãy tải lại trang để đăng nhập lại.')
  if (response.status === 403) throw new Error('Bạn không có quyền thực hiện thao tác này.')
  if (response.status === 429) throw new Error('Quá nhiều yêu cầu. Vui lòng thử lại sau.')
  if (!response.ok) throw new Error(messages[result?.code] || 'Không thể thực hiện yêu cầu. Hãy kiểm tra lại thông tin.')
  return result
}

export async function listStaff(token, signal) {
  const rows = await request(token, '/staff', 'GET', undefined, signal)
  if (!Array.isArray(rows)) throw new Error('Không tải được danh sách nhân viên.')
  return rows
}

export async function updateStaff(token, action, person, fields) {
  if (action === 'create') return request(token, '/staff', 'POST', fields)
  if (action === 'role') return request(token, '/staff/' + person.id + '/role', 'PUT', { role: fields.role })

  const confirmation = await request(token, '/auth/confirm-password', 'POST', { password: fields.password })
  if (!confirmation?.confirmedToken) throw new Error('Chưa xác nhận được mật khẩu.')
  const path = '/accounts/' + person.id
  if (action === 'delete') return request(confirmation.confirmedToken, path, 'DELETE')
  return request(confirmation.confirmedToken, path + '/' + action, 'POST',
    action === 'lock' ? { reason: fields.reason } : undefined)
}
