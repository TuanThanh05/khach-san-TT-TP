import { useState } from 'react'
import GoogleButton from '../../components/GoogleButton.jsx'
import PasswordInput from '../../components/PasswordInput.jsx'
import { postAuth } from '../../services/auth.js'

const forms = {
  login: ['Chào mừng trở lại.', 'Đăng nhập vào tài khoản của bạn.', 'Đăng nhập'],
  register: ['Tạo tài khoản.', 'Nhập email để nhận liên kết hoàn tất đăng ký.', 'Đăng ký'],
  'forgot-password': ['Quên mật khẩu?', 'Nhập email để nhận hướng dẫn đặt lại mật khẩu.', 'Gửi yêu cầu'],
  'complete-registration': ['Hoàn tất đăng ký', 'Điền thông tin để tạo tài khoản TT Hotel.', 'Tạo tài khoản'],
  'reset-password': ['Đặt lại mật khẩu', 'Chọn mật khẩu mới cho tài khoản của bạn.', 'Lưu mật khẩu'],
}

export default function AuthPage({ action, onLogin, link }) {
  const [title, subtitle, button] = forms[action]
  const login = action === 'login'
  const register = action === 'register'
  const complete = action === 'complete-registration'
  const needsLink = complete || action === 'reset-password'
  const preview = import.meta.env.DEV && action === 'reset-password' && !link
  const [pending, setPending] = useState(false)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  async function send(endpoint, fields) {
    if (pending) return
    setError('')
    setPending(true)
    try {
      const result = await postAuth(endpoint, fields)
      if (endpoint === 'google' || login) {
        await onLogin(result.accessToken)
      } else if (needsLink) {
        setMessage(complete ? 'Tài khoản đã được tạo. Bạn có thể đăng nhập.' : 'Đã đổi mật khẩu. Bạn có thể đăng nhập lại.')
      } else {
        setMessage('Vui lòng kiểm tra hộp thư và thư mục spam để xem hướng dẫn tiếp theo.')
      }
    } catch (err) {
      setError(err instanceof TypeError ? 'Không thể kết nối máy chủ. Vui lòng thử lại.' : err.message)
    } finally {
      setPending(false)
    }
  }

  function submit(event) {
    event.preventDefault()
    const fields = Object.fromEntries(new FormData(event.currentTarget))
    if (needsLink && fields.password !== fields.confirmPassword) {
      setError('Mật khẩu xác nhận chưa khớp.')
      return
    }
    if (preview) {
      setError('')
      setMessage('Hai mật khẩu đã khớp. Bản xem thử không lưu mật khẩu.')
      return
    }
    send(action, { ...fields, ...link })
  }

  if (needsLink && !preview && (!link?.token || !link.userId)) {
    return (
      <>
        <h1>Liên kết không hợp lệ</h1>
        <a href={complete ? '#/dang-ky' : '#/quen-mat-khau'}>Yêu cầu liên kết mới →</a>
      </>
    )
  }

  if (message) {
    return (
      <div role="status">
        <h1>{preview ? 'Xem thử' : needsLink ? 'Hoàn tất' : 'Kiểm tra email'}</h1>
        <p>{message}</p>
        <a href="#/dang-nhap">Quay lại đăng nhập →</a>
      </div>
    )
  }

  return (
    <>
      <h1>{title}</h1>
      <p>{preview ? 'Bản xem thử. Hãy dùng mật khẩu mẫu, dữ liệu sẽ không được gửi đi.' : subtitle}</p>
      {(login || register) && <GoogleButton register={register} onCredential={credential => send('google', { credential })} />}
      <form onSubmit={submit} aria-busy={pending}>
        {login && (
          <>
            <label className="auth-field">Email hoặc tên đăng nhập
              <input name="account" autoComplete="username" autoCapitalize="none" required />
            </label>
            <PasswordInput label="Mật khẩu" name="password" current />
            <a className="auth-forgot" href="#/quen-mat-khau">Quên mật khẩu?</a>
          </>
        )}
        {(register || action === 'forgot-password') && (
          <label className="auth-field">Email
            <input type="email" name="email" autoComplete="email" maxLength={256} required />
          </label>
        )}
        {complete && (
          <>
            <label className="auth-field">Họ và tên
              <input name="fullName" autoComplete="name" maxLength={150} required />
            </label>
            <label className="auth-field">Tên đăng nhập
              <input name="username" autoComplete="username" pattern="[a-zA-Z0-9_]{4,30}" required />
              <small>4–30 ký tự, gồm chữ cái không dấu, số hoặc dấu gạch dưới.</small>
            </label>
          </>
        )}
        {needsLink && (
          <>
            <PasswordInput label={complete ? 'Mật khẩu' : 'Mật khẩu mới'} name="password" />
            <small>12–100 ký tự, gồm chữ hoa, chữ thường và số.</small>
            <PasswordInput label="Xác nhận mật khẩu" name="confirmPassword" />
          </>
        )}
        {error && <div className="auth-error" role="alert">{error}</div>}
        <button className="auth-submit" disabled={pending}>
          {pending ? 'Đang xử lý…' : button}
          <span aria-hidden="true">{pending ? '' : '→'}</span>
        </button>
      </form>
      <div className="auth-switch">
        {login ? <>Chưa có tài khoản? <a href="#/dang-ky">Đăng ký</a></>
          : register ? <>Đã có tài khoản? <a href="#/dang-nhap">Đăng nhập</a></>
          : <a href="#/dang-nhap">← Quay lại đăng nhập</a>}
      </div>
    </>
  )
}
