import { useEffect, useRef, useState } from 'react'
import { motion } from 'motion/react'
import { actionNames, roleNames } from '../../pages/admin/staffRoles.js'
import Icon from './Icon.jsx'

export default function StaffDialog({ action, person, managerExists, admin, demo, close, save }) {
  const ref = useRef(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [reason, setReason] = useState('')
  const creating = action === 'create'
  const roleForm = creating || action === 'role'
  const title = actionNames[action]

  useEffect(() => {
    const dialog = ref.current
    dialog.showModal()
    return () => dialog.close()
  }, [])

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    const fields = Object.fromEntries(new FormData(event.currentTarget))
    for (const key of ['reason', 'fullName', 'email']) {
      if (key in fields) fields[key] = fields[key].trim()
    }
    if (creating && !fields.fullName) return setError('Hãy nhập họ và tên.')
    if (action === 'lock' && !fields.reason) return setError('Hãy nhập lý do khóa.')
    setBusy(true)
    setError('')
    try {
      await save(action, person, fields)
    } catch (err) {
      setError(err instanceof TypeError ? 'Không thể kết nối máy chủ. Hãy kiểm tra lại danh sách.' : err.message)
      setBusy(false)
    }
  }

  return (
    <motion.dialog className="customer-dialog staff-dialog" ref={ref} aria-labelledby="staff-title"
      initial={{ opacity: 0, scale: .97 }} animate={{ opacity: 1, scale: 1 }}
      exit={{ opacity: 0, scale: .97 }} transition={{ duration: .14 }}
      onCancel={event => { event.preventDefault(); if (!busy) close() }}>
      <form onSubmit={submit}>
        <div className="admin-bar">
          <h2 id="staff-title">{title}</h2>
          <button type="button" disabled={busy} aria-label="Đóng" onClick={close}><Icon name="close" /></button>
        </div>
        {creating ? (
          <>
            <label>Họ và tên<input name="fullName" required maxLength={150} /></label>
            <label>Email<input type="email" name="email" required maxLength={256} /></label>
            <label>Số điện thoại<input type="tel" name="phone" required pattern="0[0-9]{9}"
              title="10 chữ số, bắt đầu bằng số 0" maxLength={10} /></label>
          </>
        ) : (
          <div className="dialog-user">
            <strong>{person.fullName}</strong>{person.email}
            <span>{roleNames[person.role]}</span>
          </div>
        )}
        {roleForm ? (
          <>
            <label>{creating ? 'Vai trò' : 'Vai trò mới'}
              <select name="role" required defaultValue="">
                <option disabled value="">Chọn vai trò</option>
                {Object.entries(roleNames).map(([role, label]) => {
                  if (role === 'Admin' || role === person?.role || (role === 'Manager' && !admin)) return null
                  const disabled = role === 'Manager' && managerExists
                  return <option key={role} value={role} disabled={disabled}>{label}{disabled && ' (đã có quản lý)'}</option>
                })}
              </select>
            </label>
            <p>{demo ? 'Chỉ thay đổi dữ liệu mẫu. Không gửi email.' : creating
              ? 'Nhân viên sẽ nhận email để hoàn tất đăng ký.' : 'Nhân viên sẽ cần đăng nhập lại sau khi đổi vai trò.'}</p>
          </>
        ) : (
          <>
            {action === 'lock' && (
              <label>Lý do khóa
                <textarea name="reason" required maxLength={500} rows={3} value={reason}
                  onChange={event => setReason(event.target.value)} />
                <small>{reason.length} / 500</small>
              </label>
            )}
            {action === 'delete' && <p>Thao tác xóa tài khoản này không thể hoàn tác.</p>}
            {demo ? (
              <label>Nhập DEMO để xác nhận trên dữ liệu mẫu
                <input required pattern="DEMO" title="Nhập DEMO" autoComplete="off" />
              </label>
            ) : (
              <label>Mật khẩu của bạn<input type="password" name="password" autoComplete="current-password" required /></label>
            )}
          </>
        )}
        {error && <p className="auth-error" role="alert">{error}</p>}
        <div className="admin-actions">
          <button type="button" disabled={busy} onClick={close}>Hủy</button>
          <button className="solid" disabled={busy}>{busy ? 'Đang xử lý…' : action === 'role' ? 'Lưu thay đổi' : title}</button>
        </div>
      </form>
    </motion.dialog>
  )
}
