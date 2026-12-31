import { useEffect, useRef } from 'react'
import { motion } from 'motion/react'
import Icon from './Icon.jsx'

const labels = { lock: 'Khóa tài khoản', unlock: 'Mở khóa tài khoản', delete: 'Xóa tài khoản' }

export default function CustomerDialog({ customer, action, cancel, confirm }) {
  const ref = useRef(null)
  useEffect(() => {
    const dialog = ref.current
    dialog.showModal()
    return () => dialog.close()
  }, [])

  function submit(event) {
    event.preventDefault()
    const reason = event.currentTarget.elements.reason?.value.trim() || ''
    confirm(customer, action, reason)
  }

  return (
    <motion.dialog className="customer-dialog" ref={ref} aria-labelledby="dialog-title"
      initial={{ opacity: 0, scale: .97 }} animate={{ opacity: 1, scale: 1 }}
      exit={{ opacity: 0, scale: .97 }} transition={{ duration: .14 }}
      onCancel={event => { event.preventDefault(); cancel() }}>
      <form onSubmit={submit}>
        <div className="admin-bar">
          <h2 id="dialog-title">{labels[action]}</h2>
          <button type="button" aria-label="Đóng" onClick={cancel}><Icon name="close" /></button>
        </div>
        <div className="dialog-user"><strong>{customer.name}</strong>{customer.email}</div>
        {action === 'lock' && (
          <label>Lý do khóa
            <textarea name="reason" required maxLength={500} rows={3} placeholder="Nhập lý do khóa tài khoản"
              onChange={event => event.target.setCustomValidity(event.target.value.trim() ? '' : 'Hãy nhập lý do khóa.')} />
          </label>
        )}
        <label>Nhập <b>DEMO</b> để xác nhận
          <input name="confirmation" autoComplete="off" required pattern="DEMO" title="Nhập DEMO" />
        </label>
        <p>Chỉ áp dụng cho dữ liệu mẫu. Không nhập mật khẩu thật.</p>
        <div className="admin-actions">
          <button type="button" onClick={cancel}>Hủy</button>
          <button className="solid">{labels[action]}</button>
        </div>
      </form>
    </motion.dialog>
  )
}
