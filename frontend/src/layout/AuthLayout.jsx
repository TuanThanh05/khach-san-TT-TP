import { useRef } from 'react'
import { AnimatePresence, motion, useReducedMotion } from 'motion/react'
import Header from '../components/Header.jsx'

const year = new Date().getFullYear()
const slide = {
  enter: direction => ({ x: 16 * direction, opacity: 0 }),
  center: { x: 0, opacity: 1 },
  exit: direction => ({ x: -16 * direction, opacity: 0 }),
}

export default function AuthLayout({ page, children, user, onLogout }) {
  const reduced = useReducedMotion()
  const direction = page === '#/dang-nhap' ? -1 : 1
  const main = useRef(null)

  return (
    <div className="auth-layout">
      <Header page={page} user={user} onLogout={onLogout} />
      <main ref={main} tabIndex={-1}>
        <AnimatePresence mode="wait" initial={false} custom={direction}
          onExitComplete={() => main.current?.focus({ preventScroll: true })}>
          <motion.section key={page} className="auth-content"
            custom={direction} variants={slide} initial="enter" animate="center" exit="exit"
            transition={{ duration: reduced ? 0 : 0.14, ease: 'easeOut' }}>
            {children}
          </motion.section>
        </AnimatePresence>
      </main>
      <footer>© {year} TT Hotel</footer>
    </div>
  )
}
