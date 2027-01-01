import { useEffect, useRef, useState } from 'react'
import { AnimatePresence, motion } from 'motion/react'
import StaffDialog from '../../components/admin/StaffDialog.jsx'
import Icon from '../../components/admin/Icon.jsx'
import { listStaff, updateStaff } from '../../services/staff.js'
import { normalize } from './previewData.js'
import { actionNames, roleNames } from './staffRoles.js'

const pageSize = 10

function StaffRow({ person, expanded, toggle, choose, admin, managerExists }) {
  const row = useRef(null)
  const { id, fullName, email, phone, role, isLocked } = person
  const status = isLocked ? 'Đã khóa' : 'Hoạt động'
  const blocked = isLocked && role === 'Manager' && managerExists
  const fields = [
    ['Mã tài khoản', id], ['Họ và tên', fullName], ['Email', email], ['Số điện thoại', phone],
    ['Vai trò', roleNames[role]], ['Trạng thái', status],
  ]
  return (
    <tbody ref={row} className={expanded ? 'expanded' : ''}>
      <tr className="customer-row" onClick={toggle}>
        <td>
          <button aria-expanded={expanded} aria-controls={'staff-' + id} aria-label={'Chi tiết ' + fullName}>
            <Icon name="next" />{id}
          </button>
        </td>
        <td>{fullName}</td><td>{email}</td><td>{roleNames[role]}</td>
        <td><span className="admin-status">{isLocked ? '○' : '●'}</span>{status}</td>
      </tr>
      <tr className="customer-detail" id={'staff-' + id} inert={!expanded} aria-hidden={!expanded}>
        <td colSpan={5}>
          <AnimatePresence initial={false}>
            {expanded && (
              <motion.div initial={{ height: 0, opacity: 0 }} animate={{ height: 'auto', opacity: 1 }}
                onAnimationComplete={() => {
                  if (row.current?.classList.contains('expanded')) {
                    row.current.scrollIntoView({ block: 'nearest', inline: 'nearest' })
                  }
                }}
                exit={{ height: 0, opacity: 0 }} transition={{ duration: .18, ease: 'easeOut' }}>
                <div className="customer-info">
                  <h2>{role === 'Admin' ? 'Thông tin tài khoản' : 'Thông tin nhân viên'}</h2>
                  <dl>
                    {fields.map(([label, value]) => (
                      <div key={label}><dt>{label}</dt><dd>{value || 'Chưa cập nhật'}</dd></div>
                    ))}
                    {isLocked && (
                      <div className="lock-reason">
                        <dt>Lý do khóa</dt>
                        <dd>{person.lockReason?.trim() || 'Chưa có thông tin'}</dd>
                      </div>
                    )}
                  </dl>
                  {blocked && <p>Không thể mở khóa khi đã có quản lý khác đang hoạt động.</p>}
                  {role !== 'Admin' && (admin || role !== 'Manager') && (
                    <div className="admin-actions staff-actions">
                      <button onClick={() => choose('role')}>Thay đổi vai trò</button>
                      <button disabled={blocked} onClick={() => choose(isLocked ? 'unlock' : 'lock')}>
                        {isLocked ? 'Mở khóa tài khoản' : 'Khóa tài khoản'}
                      </button>
                      {admin && <button className="solid" onClick={() => choose('delete')}>Xóa tài khoản</button>}
                    </div>
                  )}
                </div>
              </motion.div>
            )}
          </AnimatePresence>
        </td>
      </tr>
    </tbody>
  )
}

export default function StaffPage({ session, samples, setSamples }) {
  const admin = !session || session.profile.roles.includes('Admin')
  const [rows, setRows] = useState([])
  const [revision, setRevision] = useState(0)
  const [loading, setLoading] = useState(Boolean(session))
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [dialog, setDialog] = useState(null)
  const [selected, setSelected] = useState(null)
  const [page, setPage] = useState(1)
  const [query, setQuery] = useState('')
  const [role, setRole] = useState('')
  const [status, setStatus] = useState('')
  const staff = session ? rows : samples

  useEffect(() => {
    if (!session) return
    const controller = new AbortController()
    listStaff(session.accessToken, controller.signal)
      .then(setRows)
      .catch(err => {
        if (!controller.signal.aborted) {
          setRows([])
          setError(err instanceof TypeError ? 'Không thể kết nối máy chủ.' : err.message)
        }
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [revision, session])

  const employees = staff.filter(row => row.role !== 'Admin')
  const managerExists = employees.some(row => row.role === 'Manager' && !row.isLocked)
  const roles = Object.keys(roleNames).filter(key => admin || key !== 'Manager')
  const term = normalize(query.trim())
  const filtered = staff.filter(row =>
    (!role || row.role === role) && (!status || row.isLocked === (status === 'locked')) &&
    normalize([row.fullName, row.email, row.phone, row.id].join(' ')).includes(term))
  const pages = Math.max(1, Math.ceil(filtered.length / pageSize))
  const current = Math.min(page, pages)
  const start = (current - 1) * pageSize

  function navigate(next = 1) {
    setPage(next)
    setSelected(null)
    setNotice('')
  }

  function reload() {
    setSelected(null)
    setError('')
    setLoading(Boolean(session))
    setRevision(value => value + 1)
  }

  async function save(action, person, fields) {
    let result
    if (session) {
      result = await updateStaff(session.accessToken, action, person, fields)
    } else if (action === 'create') {
      if (staff.some(row => row.email.toLowerCase() === fields.email.toLowerCase())) {
        throw new Error('Email này đã được sử dụng.')
      }
      const id = Math.max(...staff.map(row => row.id)) + 1
      setSamples([{ ...fields, id, isLocked: false }, ...staff])
    } else if (action === 'delete') {
      setSamples(staff.filter(row => row.id !== person.id))
    } else {
      const patch = action === 'role'
        ? { role: fields.role }
        : { isLocked: action === 'lock', lockReason: action === 'lock' ? fields.reason : null }
      setSamples(staff.map(row => row.id === person.id ? { ...row, ...patch } : row))
    }
    setDialog(null)
    if (action === 'create') {
      setPage(1)
      setQuery('')
      setRole('')
      setStatus('')
    }
    setNotice(result?.emailSent === false ? 'Đã tạo tài khoản nhưng chưa gửi được email xác nhận.'
      : actionNames[action] + ' thành công' + (session ? '.' : ' trong bản thử.'))
    reload()
  }

  return (
    <>
      <div className="admin-bar">
        <h1>Nhân viên</h1>
        <button className="solid" disabled={loading || !!error} onClick={() => setDialog({ action: 'create' })}>
          + Thêm nhân viên
        </button>
      </div>
      <p>Quản lý tài khoản và phân quyền nhân viên khách sạn.</p>
      <div className="admin-stats staff-stats">
        {roles.map(key => (
          <div key={key}>
            <span>{key === 'Admin' ? 'Tổng nhân viên' : roleNames[key]}</span>
            <strong>{loading || error ? '—' : key === 'Admin' ? employees.length : employees.filter(row => row.role === key).length}</strong>
          </div>
        ))}
      </div>
      <div className="customer-tools">
        <label><Icon name="search" />
          <input type="search" aria-label="Tìm nhân viên" placeholder="Tìm tên, email, số điện thoại hoặc ID"
            value={query} onChange={event => { setQuery(event.target.value); navigate() }} />
        </label>
        <select aria-label="Vai trò" value={role} onChange={event => { setRole(event.target.value); navigate() }}>
          <option value="">Tất cả vai trò</option>
          {roles.map(key => <option key={key} value={key}>{roleNames[key]}</option>)}
        </select>
        <select aria-label="Trạng thái" value={status} onChange={event => { setStatus(event.target.value); navigate() }}>
          <option value="">Tất cả trạng thái</option>
          <option value="active">Hoạt động</option>
          <option value="locked">Đã khóa</option>
        </select>
        <button disabled={loading} aria-label="Làm mới" title="Làm mới" onClick={() => {
          setQuery(''); setRole(''); setStatus(''); navigate(); reload()
        }}><Icon name="refresh" /></button>
      </div>
      {notice && <p role="status" className="admin-notice">{notice}</p>}
      {error && <p role="alert" className="admin-notice">{error}</p>}
      {loading && <p role="status">Đang tải nhân viên…</p>}
      {!loading && !error && (
        <div className="admin-scroll">
          <table aria-label="Nhân viên" className="staff-table">
            <thead><tr><th>ID</th><th>Họ tên</th><th>Email</th><th>Vai trò</th><th>Trạng thái</th></tr></thead>
            {filtered.slice(start, start + pageSize).map(person => (
              <StaffRow key={person.id} person={person} expanded={selected === person.id} admin={admin}
                managerExists={managerExists} toggle={() => setSelected(selected === person.id ? null : person.id)}
                choose={action => setDialog({ person, action })} />
            ))}
            {!filtered.length && <tbody><tr><td colSpan={5}>Không tìm thấy tài khoản phù hợp.</td></tr></tbody>}
          </table>
        </div>
      )}
      {!loading && filtered.length > 0 && (
        <div className="admin-bar pagination">
          <span>Hiển thị {start + 1}–{Math.min(start + pageSize, filtered.length)} trên {filtered.length} tài khoản</span>
          <nav aria-label="Trang nhân viên">
            <button aria-label="Trang trước" disabled={current === 1} onClick={() => navigate(current - 1)}>←</button>
            {Array.from({ length: pages }, (_, i) => (
              <button key={i} aria-current={current === i + 1 ? 'page' : undefined} onClick={() => navigate(i + 1)}>{i + 1}</button>
            ))}
            <button aria-label="Trang sau" disabled={current === pages} onClick={() => navigate(current + 1)}>→</button>
          </nav>
        </div>
      )}
      <AnimatePresence>
        {dialog && <StaffDialog {...dialog} demo={!session} admin={admin} managerExists={managerExists}
          close={() => setDialog(null)} save={save} />}
      </AnimatePresence>
    </>
  )
}
