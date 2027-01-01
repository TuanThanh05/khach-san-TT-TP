import { useState } from 'react'
import Icon from '../../components/admin/Icon.jsx'

export function DataTable({ columns, rows }) {
  return (
    <div className="admin-scroll">
      <table>
        <thead><tr>{columns.map(title => <th key={title}>{title}</th>)}</tr></thead>
        <tbody>{rows.map((row, i) => (
          <tr key={i}>{row.map((value, j) => <td key={j}>{value}</td>)}</tr>
        ))}</tbody>
      </table>
    </div>
  )
}

export function LogTable({ rows }) {
  return <DataTable columns={['Người thực hiện', 'Hành động', 'Kết quả', 'Thời gian']} rows={rows} />
}

export default function DashboardPage({ base, customers, logs, staff }) {
  const [updated, setUpdated] = useState('')
  const stats = [
    ['Khách hàng', customers.length, 'customers'],
    ['Nhân viên', staff.filter(row => row.role !== 'Admin').length, 'staff'],
    ['Khách đã khóa', customers.filter(c => c.reason).length, 'customers'],
  ]
  return (
    <>
      <div className="admin-bar">
        <h1>Tổng quan</h1>
        <button onClick={() => setUpdated(new Date().toLocaleTimeString('vi-VN'))}>
          <Icon name="refresh" />Làm mới
        </button>
      </div>
      <p>Quản lý và theo dõi hoạt động hệ thống.{updated && ' Cập nhật lúc ' + updated + '.'}</p>
      <div className="admin-stats">
        {stats.map(([title, value, path]) => (
          <a key={title} href={base + '/' + path}>
            <span><Icon name={path} />{title}</span>
            <strong>{value}</strong>
          </a>
        ))}
      </div>
      <div className="admin-bar">
        <h2>Hoạt động gần đây</h2>
        <a href={base + '/system'}>Xem tất cả →</a>
      </div>
      <LogTable rows={logs.slice(0, 5)} />
      <h2>Thao tác nhanh</h2>
      <div className="admin-actions">
        <a className="solid" href={base + '/customers'}>Quản lý khách hàng</a>
        <a href={base + '/staff'}>Xem nhân viên</a>
        <a href={base + '/settings'}>Cài đặt</a>
      </div>
    </>
  )
}
