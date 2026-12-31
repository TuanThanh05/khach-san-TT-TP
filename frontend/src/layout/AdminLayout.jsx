import { useState } from 'react'
import { MotionConfig } from 'motion/react'
import AdminSidebar from '../components/admin/AdminSidebar.jsx'
import CustomersPage from '../pages/admin/CustomersPage.jsx'
import DashboardPage, { DataTable, LogTable } from '../pages/admin/DashboardPage.jsx'
import { customers as samples, logs as initialLogs, staff } from '../pages/admin/previewData.js'
import { sections } from '../pages/admin/sections.js'

const actions = { lock: 'Khóa', unlock: 'Mở khóa', delete: 'Xóa' }

export default function AdminLayout({ page, base }) {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem('admin-collapsed') === 'true')
  const [customers, setCustomers] = useState(samples)
  const [logs, setLogs] = useState(initialLogs)
  const [current, title] = sections.find(([id]) => page === base + '/' + id) ?? sections[0]

  function toggle() {
    setCollapsed(!collapsed)
    localStorage.setItem('admin-collapsed', String(!collapsed))
  }

  function change(person, action, reason) {
    if (action === 'delete') {
      setCustomers(rows => rows.filter(row => row.id !== person.id))
    } else {
      setCustomers(rows => rows.map(row => row.id === person.id ? { ...row, reason } : row))
    }
    const label = actions[action] + ' tài khoản ' + person.name
    const time = new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
    setLogs(rows => [['Quản trị viên', label, 'Thành công', time], ...rows])
    return label + ' thành công trong bản thử.'
  }

  return (
    <MotionConfig reducedMotion="user">
      <div className={collapsed ? 'admin collapsed' : 'admin'}>
        <AdminSidebar base={base} current={current} collapsed={collapsed} toggle={toggle}
          exit={() => { window.location.hash = '#/' }} />
        <div className="admin-body">
          <header className="admin-top">
            <a href={base}>Admin</a><span>/</span>{title}
            <small>Dữ liệu mẫu</small><strong>Trần Minh Anh</strong>
          </header>
          <main>
            {current === 'overview' && <DashboardPage customers={customers} logs={logs} base={base} />}
            {current === 'customers' && <CustomersPage customers={customers} change={change} />}
            {current === 'staff' && <><h1>Nhân viên</h1><DataTable columns={['Họ tên', 'Vai trò']} rows={staff} /></>}
            {current === 'system' && <><h1>Nhật ký hệ thống</h1><LogTable rows={logs} /></>}
            {current === 'business' && <><h1>Nhật ký nghiệp vụ</h1><LogTable rows={[
              ['Bùi Đức Long', 'Cập nhật hạng phòng', 'Thành công', '14:30'],
              ['Ngô Thanh Hà', 'Nhận phòng', 'Thành công', '14:12'],
            ]} /></>}
            {current === 'settings' && <><h1>Cài đặt</h1><DataTable columns={['Thuộc tính', 'Giá trị mẫu']}
              rows={[[ 'Tên khách sạn', 'TT Hotel' ], ['Đặt phòng trực tuyến', 'Đang mở']]} /></>}
          </main>
        </div>
      </div>
    </MotionConfig>
  )
}
