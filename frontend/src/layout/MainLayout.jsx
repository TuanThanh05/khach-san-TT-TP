import Header from '../components/Header.jsx'
import Sidebar from '../components/Sidebar.jsx'
import Footer from '../components/Footer.jsx'

export default function MainLayout({ page, children, user, onLogout }) {
  return (
    <div className="main-layout">
      <Header page={page} user={user} onLogout={onLogout} />
      {!user && <Sidebar />}
      <main>{children}</main>
      <Footer />
    </div>
  )
}
