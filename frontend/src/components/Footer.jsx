import { useEffect, useState } from 'react'
import { getPublicSettings } from '../services/settings.js'
import Brand from './Brand.jsx'

const year = new Date().getFullYear()
const socialLinks = [
  ['Facebook', import.meta.env.VITE_FACEBOOK_URL],
  ['Instagram', import.meta.env.VITE_INSTAGRAM_URL],
].filter(([, url]) => url?.startsWith('https://'))

export default function Footer() {
  const [settings, setSettings] = useState(null)

  useEffect(() => {
    const controller = new AbortController()
    getPublicSettings(controller.signal)
      .then(setSettings)
      .catch(() => {
        if (!controller.signal.aborted) setSettings({})
      })
    return () => controller.abort()
  }, [])

  const { hotelName, phone, email, address } = settings ?? {}

  return (
    <footer className="site-footer">
      <div className="footer-inner">
        <div className="footer-grid">
          <div className="footer-brand">
            <Brand />
            <p>{hotelName || 'Khách sạn TT TP'}</p>
          </div>
          <nav aria-label="Khám phá">
            <h2>Khám phá</h2>
            <a href="#/">Trang chủ</a>
            <a href="#/hang-phong">Hạng phòng</a>
            <a href="#/lien-he">Liên hệ</a>
          </nav>
          <nav aria-label="Hỗ trợ">
            <h2>Hỗ trợ</h2>
            <a href="#/dieu-khoan">Điều khoản</a>
            <a href="#/bao-mat">Bảo mật</a>
            <a href="#/huy-phong">Hủy phòng</a>
          </nav>
          <div className="footer-contact">
            <h2>Liên hệ</h2>
            <address>
              {!settings && <span>Đang tải thông tin…</span>}
              {phone && <a href={`tel:${phone.replace(/[^+\d]/g, '')}`}>{phone}</a>}
              {email && <a href={`mailto:${email}`}>{email}</a>}
              {address && <span>{address}</span>}
              {settings && !phone && !email && !address && <span>Thông tin đang cập nhật.</span>}
            </address>
          </div>
        </div>
        <div className="footer-bottom">
          <small>© {year} TT Hotel. All rights reserved.</small>
          {socialLinks.length > 0 && (
            <div className="footer-social">
              {socialLinks.map(([label, url]) => <a key={label} href={url}>{label}</a>)}
            </div>
          )}
        </div>
      </div>
    </footer>
  )
}
