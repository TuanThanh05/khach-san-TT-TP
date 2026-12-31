import { useState } from 'react'

export default function PasswordInput({ name, label, current = false }) {
  const [visible, setVisible] = useState(false)
  return (
    <div className="auth-field">
      <label htmlFor={name}>{label}</label>
      <div className="password-input">
        <input id={name} name={name} type={visible ? 'text' : 'password'} required
          minLength={current ? undefined : 12} maxLength={current ? undefined : 100}
          autoComplete={current ? 'current-password' : 'new-password'} />
        <button type="button" aria-label={visible ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
          aria-controls={name} onClick={() => setVisible(!visible)}>
          <svg width="21" height="21" viewBox="0 0 24 24" aria-hidden="true">
            <path d="M2 12Q12 -3 22 12Q12 27 2 12Z" />
            <circle cx="12" cy="12" r="3" />
            {visible && <path d="M3 3L21 21" />}
          </svg>
        </button>
      </div>
    </div>
  )
}
