import { useEffect, useRef, useState } from 'react'

const clientId = import.meta.env.VITE_GOOGLE_CLIENT_ID
let sdk

function loadGoogle() {
  if (!sdk) {
    sdk = new Promise((resolve, reject) => {
      const script = document.createElement('script')
      script.src = 'https://accounts.google.com/gsi/client'
      script.async = true
      script.onload = () => resolve(window.google.accounts.id)
      script.onerror = reject
      document.head.appendChild(script)
    })
  }
  return sdk
}

export default function GoogleButton({ onCredential, register }) {
  const container = useRef(null)
  const [failed, setFailed] = useState(false)
  const callback = useRef(onCredential)
  useEffect(() => { callback.current = onCredential }, [onCredential])

  useEffect(() => {
    if (!clientId) return
    const element = container.current
    let active = true
    let observer
    loadGoogle().then(google => {
      if (!active) return
      google.initialize({ client_id: clientId, callback: ({ credential }) => {
        if (active) callback.current(credential)
      } })
      let width = 0
      observer = new ResizeObserver(() => {
        const next = element.clientWidth
        if (!next || next === width) return
        width = next
        element.replaceChildren()
        google.renderButton(element, {
          width,
          locale: 'vi',
          shape: 'rectangular',
          size: 'large',
          theme: 'outline',
          logo_alignment: 'center',
          text: register ? 'signup_with' : 'signin_with',
        })
      })
      observer.observe(element)
    }).catch(() => { if (active) setFailed(true) })
    return () => {
      active = false
      observer?.disconnect()
    }
  }, [register])

  if (!clientId || failed) return null
  return (
    <>
      <div className="auth-google" ref={container} />
      <div className="auth-divider">hoặc</div>
    </>
  )
}
