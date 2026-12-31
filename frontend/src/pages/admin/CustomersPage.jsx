import { useState, useRef } from 'react'
import { AnimatePresence, motion } from 'motion/react'
import Icon from '../../components/admin/Icon.jsx'
import CustomerDialog from '../../components/admin/CustomerDialog.jsx'
import { normalize } from './previewData.js'

const pageSize = 10

function CustomerRow({ person, expanded, toggle, choose }) {
  const status = person.reason ? 'Đã khóa' : 'Hoạt động'
  const fields = [
    ['Họ và tên', person.name], ['Tên đăng nhập', person.username],
    ['Email', person.email], ['Số điện thoại', person.phone],
    ['Xác thực email', person.verified ? 'Đã xác thực' : 'Chưa xác thực'], ['Vai trò', 'Khách hàng'],
    ['Ngày tạo tài khoản', person.created], ['Trạng thái', status],
  ]
  return (
    <tbody className={expanded ? 'expanded' : ''}>
      <tr className="customer-row" onClick={toggle}>
        <td>
          <button aria-expanded={expanded} aria-controls={'info-' + person.id}
            aria-label={'Chi tiết ' + person.name}><Icon name="next" />{person.id}</button>
        </td>
        <td>{person.name}</td>
        <td>{person.email}</td>
        <td><span className="admin-status">{person.reason ? '○' : '●'}</span>{status}</td>
      </tr>
      <tr className="customer-detail" id={'info-' + person.id} aria-hidden={!expanded} inert={!expanded}>
        <td colSpan={4}>
          <AnimatePresence initial={false}>
            {expanded && (
              <motion.div initial={{ height: 0, opacity: 0 }} animate={{ height: 'auto', opacity: 1 }}
                exit={{ height: 0, opacity: 0 }} transition={{ duration: .18, ease: 'easeOut' }}>
                <div className="customer-info">
                  <h2>Thông tin khách hàng</h2>
                  <dl>
                    {fields.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}
                    {person.reason && <div className="lock-reason"><dt>Lý do khóa</dt><dd>{person.reason}</dd></div>}
                  </dl>
                  <div className="admin-actions">
                    <button onClick={() => choose(person.reason ? 'unlock' : 'lock')}>
                      {person.reason ? 'Mở khóa tài khoản' : 'Khóa tài khoản'}
                    </button>
                    <button className="solid" onClick={() => choose('delete')}>Xóa tài khoản</button>
                  </div>
                </div>
              </motion.div>
            )}
          </AnimatePresence>
        </td>
      </tr>
    </tbody>
  )
}

export default function CustomersPage({ customers, change }) {
  const [query, setQuery] = useState('')
  const [filter, setFilter] = useState('all')
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState(null)
  const [dialog, setDialog] = useState(null)
  const [notice, setNotice] = useState('')
  const search = useRef(null)
  const term = normalize(query.trim())
  const results = customers.filter(person => {
    const match = normalize([person.name, person.email, person.username, person.id].join(' ')).includes(term)
    return match && (filter === 'all' || Boolean(person.reason) === (filter === 'locked'))
  })
  const pages = Math.max(1, Math.ceil(results.length / pageSize))
  const current = Math.min(page, pages)
  const start = (current - 1) * pageSize

  function navigate(next = 1) {
    setSelected(null)
    setPage(next)
    setNotice('')
  }

  function refresh() {
    navigate()
    setQuery('')
    setFilter('all')
    search.current.focus()
  }

  function confirm(person, action, reason) {
    const text = change(person, action, reason)
    setDialog(null)
    setNotice(text)
    if (action === 'delete' || filter !== 'all') setSelected(null)
  }

  return (
    <>
      <h1>Khách hàng</h1>
      <p>Quản lý thông tin và trạng thái tài khoản khách hàng.</p>
      <div className="customer-tools">
        <label><Icon name="search" />
          <input ref={search} type="search" placeholder="Tìm theo tên, email hoặc ID" aria-label="Tìm khách hàng"
            value={query} onChange={event => { setQuery(event.target.value); navigate() }} />
        </label>
        <select aria-label="Trạng thái" value={filter} onChange={event => { setFilter(event.target.value); navigate() }}>
          <option value="all">Tất cả trạng thái</option>
          <option value="active">Hoạt động</option>
          <option value="locked">Đã khóa</option>
        </select>
        <button onClick={refresh}><Icon name="refresh" />Làm mới</button>
      </div>
      {notice && <p role="status" className="admin-notice">{notice}</p>}
      <div className="admin-scroll">
        <table aria-label="Khách hàng">
          <thead><tr><th>ID</th><th>Họ tên</th><th>Email</th><th>Trạng thái</th></tr></thead>
          {results.slice(start, start + pageSize).map(person => (
            <CustomerRow key={person.id} person={person} expanded={selected === person.id}
              toggle={() => setSelected(selected === person.id ? null : person.id)}
              choose={action => setDialog({ person, action })} />
          ))}
          {!results.length && <tbody><tr><td colSpan={4}>Không tìm thấy khách hàng phù hợp.</td></tr></tbody>}
        </table>
      </div>
      {results.length > 0 && (
        <div className="admin-bar pagination">
          <span>Hiển thị {start + 1}–{Math.min(start + pageSize, results.length)} trên {results.length} khách hàng</span>
          <nav aria-label="Trang khách hàng">
            <button aria-label="Trang trước" disabled={current === 1} onClick={() => navigate(current - 1)}>←</button>
            {Array.from({ length: pages }, (_, i) => (
              <button key={i} aria-current={current === i + 1 ? 'page' : undefined} onClick={() => navigate(i + 1)}>{i + 1}</button>
            ))}
            <button aria-label="Trang sau" disabled={current === pages} onClick={() => navigate(current + 1)}>→</button>
          </nav>
        </div>
      )}
      <AnimatePresence>
        {dialog && <CustomerDialog customer={dialog.person} action={dialog.action} cancel={() => setDialog(null)} confirm={confirm} />}
      </AnimatePresence>
    </>
  )
}
