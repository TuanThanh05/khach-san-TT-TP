import { useEffect, useRef, useState } from 'react'

export default function Sidebar() {
  const [open, setOpen] = useState(false)
  const sidebar = useRef(null)
  const toggle = useRef(null)

  useEffect(() => {
    if (!open) return

    function closeOutside(event) {
      if (!sidebar.current.contains(event.target)) setOpen(false)
    }

    function closeOnEscape(event) {
      if (event.key === 'Escape') {
        setOpen(false)
        toggle.current.focus()
      }
    }

    document.addEventListener('pointerdown', closeOutside)
    document.addEventListener('focusin', closeOutside)
    document.addEventListener('keydown', closeOnEscape)
    return () => {
      document.removeEventListener('pointerdown', closeOutside)
      document.removeEventListener('focusin', closeOutside)
      document.removeEventListener('keydown', closeOnEscape)
    }
  }, [open])

  function selectLink() {
    setOpen(false)
    toggle.current.focus()
  }

  return (
    <aside ref={sidebar} className={open ? 'sidebar is-open' : 'sidebar'} aria-label="Tài khoản khách hàng">
      <button className="sidebar-toggle" ref={toggle} type="button"
        aria-label={open ? 'Đóng bảng tài khoản' : 'Mở bảng tài khoản'}
        aria-controls="sidebar-panel" aria-expanded={open}
        onClick={() => setOpen(value => !value)}>
        <svg width="20" height="20" viewBox="0 0 20 20" aria-hidden="true">
          <path d="m7 4 6 6-6 6" />
        </svg>
      </button>
      <div className="sidebar-panel" id="sidebar-panel" inert={!open}>
        <svg width="44" height="44" viewBox="0 0 48 48" aria-hidden="true">
          <circle cx="24" cy="15" r="9" />
          <path d="M7 42v-3c0-7 7-11 17-11s17 4 17 11v3Z" />
        </svg>
        <a href="#/dang-ky" onClick={selectLink}>Đăng ký</a>
        <a href="#/dang-nhap" onClick={selectLink}>Đăng nhập</a>
      </div>
    </aside>
  )
}
