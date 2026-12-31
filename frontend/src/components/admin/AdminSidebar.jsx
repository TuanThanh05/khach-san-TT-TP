import Brand from '../Brand.jsx'
import Icon from './Icon.jsx'
import { sections } from "../../pages/admin/sections.js"


export default function AdminSidebar({ base, current, collapsed, toggle, exit }) {
  const toggleLabel = collapsed ? 'Mở rộng thanh bên' : 'Thu gọn thanh bên'
  return (
    <aside className="admin-sidebar">
      <div className="admin-logo">
        <Brand />
        <button onClick={toggle} aria-label={toggleLabel} title={toggleLabel} aria-expanded={!collapsed}>
          <Icon name="collapse" />
        </button>
      </div>
      <nav aria-label="Quản trị">
        {sections.map(([id, label, group]) => (
          <div key={id}>
            {group && <div className="admin-group"><span>{group}</span></div>}
            <a href={id === 'overview' ? base : base + '/' + id} title={label} aria-label={label}
              aria-current={current === id ? 'page' : undefined}>
              <Icon name={id} /><span>{label}</span>
            </a>
          </div>
        ))}
      </nav>
      <div className="admin-end">
        <a href="#/" aria-label="Về trang chủ" title="Về trang chủ">
          <Icon name="back" /><span>Về trang chủ</span>
        </a>
        <button onClick={exit} aria-label="Thoát bản thử" title="Thoát bản thử">
          <Icon name="exit" /><span>Thoát bản thử</span>
        </button>
      </div>
    </aside>
  )
}
