import { useEffect, useRef, useState } from 'react'
import Brand from './Brand.jsx'

const navigation = [
  ['#/', 'Trang chủ'],
  ['#/hang-phong', 'Hạng phòng'],
  ['#/lien-he', 'Liên hệ'],
]
const staffRoles = ['Admin', 'Manager', 'Receptionist', 'Housekeeper']

export default function Header({ page, hotelName = 'TT Hotel', user, onLogout }) {
  const [open, setOpen] = useState(null)
  const header = useRef(null)
  const trigger = useRef(null)
  const name = user?.fullName || user?.email || 'Tài khoản'

  function toggle(event, menu) {
    trigger.current = event.currentTarget
    setOpen(open === menu ? null : menu)
  }

  useEffect(() => {
    if (!open) return

    function closeOutside(event) {
      if (!header.current.contains(event.target)) setOpen(null)
    }
    function escape(event) {
      if (event.key === 'Escape') {
        setOpen(null)
        trigger.current?.focus()
      }
    }
    const mobile = window.matchMedia('(max-width: 860px)')
    const close = () => setOpen(null)
    mobile.addEventListener('change', close)
    document.addEventListener('pointerdown', closeOutside)
    document.addEventListener('focusin', closeOutside)
    document.addEventListener('keydown', escape)
    return () => {
      mobile.removeEventListener('change', close)
      document.removeEventListener('pointerdown', closeOutside)
      document.removeEventListener('focusin', closeOutside)
      document.removeEventListener('keydown', escape)
    }
  }, [open])

  return (
    <header className="site-header" ref={header} onClick={event => {
      if (event.target.closest('a')) setOpen(null)
    }}>
      <div className="header-inner">
        <Brand hotelName={hotelName} />

        {user && (
          <a className="header-bell" href="#/thong-bao" aria-label="Thông báo">
            <svg width="22" height="22" viewBox="0 0 24 24" aria-hidden="true">
              <path d="M5 10a7 7 0 0 1 14 0c0 4 2 5 2 7H3c0-2 2-3 2-7ZM10 20q2 2 4 0" />
            </svg>
          </a>
        )}

        <button className="menu-toggle" aria-label={open === 'mobile' ? 'Đóng menu' : 'Mở menu'}
          aria-expanded={open === 'mobile'} aria-controls="header-menu"
          onClick={event => toggle(event, 'mobile')}>
          <svg width="26" height="26" viewBox="0 0 24 24" aria-hidden="true">
            <path d={open === 'mobile' ? 'M5 5l14 14M19 5 5 19' : 'M2 5h20M2 12h20M2 19h20'} />
          </svg>
        </button>

        <div id="header-menu" className={open === 'mobile' ? 'header-menu is-open' : 'header-menu'}>
          <nav aria-label="Điều hướng chính">
            {navigation.map(([href, label]) => (
              <a key={href} href={href} aria-current={page === href ? 'page' : undefined}>{label}</a>
            ))}
          </nav>
          {user ? (
            <div className="account">
              <button className="account-toggle" aria-expanded={open === 'account'}
                aria-controls="account-links" onClick={event => toggle(event, 'account')}>
                <span>{name}</span>
                <svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true">
                  <path d="m3 6 5 5 5-5" />
                </svg>
              </button>
              <div id="account-links" className={open ? 'account-links is-open' : 'account-links'}>
                <strong>{name}</strong>
                <small>{user.email}</small>
                <a href="#/tai-khoan">Thông tin cá nhân</a>
                <a href="#/don-dat-phong">Đơn đặt phòng của tôi</a>
                <a href="#/doi-mat-khau">Đổi mật khẩu</a>
                {user.roles?.some(role => staffRoles.includes(role)) && (
                  <a href="#/quan-ly">Trang quản lý</a>
                )}
                <button onClick={() => { setOpen(null); onLogout() }}>Đăng xuất</button>
              </div>
            </div>
          ) : (
            <div className="auth-links">
              <a href="#/dang-nhap">Đăng nhập</a>
              <a className="register" href="#/dang-ky">Đăng ký</a>
            </div>
          )}
        </div>
      </div>
    </header>
  )
}
