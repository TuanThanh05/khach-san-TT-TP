import { lazy, Suspense, useEffect, useState } from 'react'
import MainLayout from './layout/MainLayout.jsx'
import AuthLayout from './layout/AuthLayout.jsx'
import AuthPage from './pages/auth/AuthPage.jsx'
import HomePage from './pages/HomePage.jsx'
import RoomTiers from './components/RoomTiers.jsx'
import { getProfile, postAuth } from './services/auth.js'

const AdminLayout = lazy(() => import('./layout/AdminLayout.jsx'))

const authRoutes = {
  '#/dang-nhap': 'login',
  '#/dang-ky': 'register',
  '#/quen-mat-khau': 'forgot-password',
  '#/hoan-tat-dang-ky': 'complete-registration',
  '#/dat-lai-mat-khau': 'reset-password',
}

function readRoute() {
  const { pathname, hash } = window.location
  if (!hash.startsWith('#/') && ['/complete-registration', '/reset-password'].includes(pathname)) {
    const params = new URLSearchParams(hash.slice(1))
    const page = pathname === '/reset-password' ? '#/dat-lai-mat-khau' : '#/hoan-tat-dang-ky'
    return { page, link: { userId: params.get('userId'), token: params.get('token') } }
  }
  return { page: hash || '#/' }
}

function App() {
  const [{ page, link }, setRoute] = useState(readRoute)
  const [session, setSession] = useState(null)
  const user = session?.profile
  const [logoutError, setLogoutError] = useState(false)

  useEffect(() => {
    const updatePage = () => {
      if (window.location.hash.startsWith('#/') && window.location.pathname !== '/') {
        window.history.replaceState(null, '', '/' + window.location.hash)
      }
      setRoute(readRoute())
      window.scrollTo(0, 0)
    }
    window.addEventListener('hashchange', updatePage)
    return () => window.removeEventListener('hashchange', updatePage)
  }, [])

  useEffect(() => {
    if (!sessionStorage.getItem('tt-session')) return
    let active = true
    const timer = setTimeout(async () => {
      try {
        const { accessToken } = await postAuth('refresh')
        const profile = await getProfile(accessToken)
        if (active) setSession({ profile, accessToken })
      } catch {
        if (active) sessionStorage.removeItem('tt-session')
      }
    }, 0)
    return () => { active = false; clearTimeout(timer) }
  }, [])

  async function login(accessToken) {
    const profile = await getProfile(accessToken)
    sessionStorage.setItem('tt-session', '1')
    setSession({ profile, accessToken })
    window.location.hash = '#/'
  }

  async function logout() {
    try {
      await postAuth('logout')
      sessionStorage.removeItem('tt-session')
      setSession(null)
      setLogoutError(false)
      window.location.hash = '#/'
    } catch {
      setLogoutError(true)
    }
  }

  const base = page.split('/').slice(0, 2).join('/')
  const demo = import.meta.env.DEV && base === '#/admin-demo'
  const canManage = user?.roles?.some(role => ['Admin', 'Manager'].includes(role))
  if (demo || (base === '#/quan-ly' && canManage)) {
    return (
      <Suspense fallback={<p className="page-preview">Đang tải trang quản trị…</p>}>
        {!demo && logoutError && <p role="alert">Chưa thể đăng xuất. Vui lòng thử lại.</p>}
        <AdminLayout key={base} page={page} base={base} session={demo ? null : session} onLogout={logout} />
      </Suspense>
    )
  }

  if (authRoutes[page]) {
    return (
      <AuthLayout page={page} user={user} onLogout={logout}>
        <AuthPage action={authRoutes[page]} link={link} onLogin={login} />
      </AuthLayout>
    )
  }

  return (
    <MainLayout page={page} user={user} onLogout={logout}>
      {logoutError && <p role="alert">Chưa thể đăng xuất. Vui lòng thử lại.</p>}
      {page === '#/' ? <HomePage />
        : page === '#/hang-phong' ? <RoomTiers />
        : <p className="page-preview">Trang này đang được phát triển.</p>}
    </MainLayout>
  )
}

export default App
