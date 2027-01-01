import { useState } from 'react'
import { MotionConfig } from 'motion/react'
import AdminSidebar from '../components/admin/AdminSidebar.jsx'
import StaffPage from '../pages/admin/StaffPage.jsx'
import CustomersPage from '../pages/admin/CustomersPage.jsx'
import DashboardPage, { DataTable, LogTable } from '../pages/admin/DashboardPage.jsx'
import { customers as samples, logs as initialLogs, staff as sampleStaff } from '../pages/admin/previewData.js'
import { sections } from '../pages/admin/sections.js'

const actions = { lock: 'Khóa', unlock: 'Mở khóa' }

export default function AdminLayout({ page, base, session, onLogout }) {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem('admin-collapsed') === 'true')
  const [customers, setCustomers] = useState(samples)
  const [logs, setLogs] = useState(initialLogs)
  const [staff, setStaff] = useState(sampleStaff)
  const showPreviewPages = !session || (import.meta.env.DEV && session.profile.roles.includes('Admin'))
  const available = showPreviewPages ? sections : sections.filter(([id]) => id === 'staff')
  const [current, title] = available.find(([id]) => page === base + '/' + id) ?? available[0]

  function toggle() {
    setCollapsed(!collapsed)
    localStorage.setItem('admin-collapsed', String(!collapsed))
  }

  function change(person, action, reason) {
    setCustomers(rows => rows.map(row => row.id === person.id ? { ...row, reason } : row))
    const label = actions[action] + ' tài khoản ' + person.name
    const time = new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
    setLogs(rows => [['Quản trị viên', label, 'Thành công', time], ...rows])
    return label + ' thành công trong bản thử.'
  }

  return (
    <MotionConfig reducedMotion="user">
      <div className={collapsed ? 'admin collapsed' : 'admin'}>
        <AdminSidebar base={base} current={current} collapsed={collapsed} toggle={toggle}
          sections={available} exitLabel={session ? 'Đăng xuất' : 'Thoát bản thử'}
          exit={session ? onLogout : () => { window.location.hash = '#/' }} />
        <div className="admin-body">
          <header className="admin-top">
            <a href={base}>{session && !session.profile.roles.includes('Admin') ? 'Quản lý' : 'Admin'}</a><span>/</span>{title}
            <small>{session && current === 'staff' ? 'Dữ liệu thật' : 'Dữ liệu mẫu'}</small>
            <strong>{session ? session.profile.fullName || session.profile.email : 'Trần Minh Anh'}</strong>
          </header>
          <main>
            {current === 'overview' && <DashboardPage staff={staff} customers={customers} logs={logs} base={base} />}
            {current === 'customers' && <CustomersPage customers={customers} change={change} />}
            {current === 'staff' && <StaffPage session={session} samples={staff} setSamples={setStaff} />}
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
