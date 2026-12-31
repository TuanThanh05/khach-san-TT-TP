import { motion, useReducedMotion } from 'motion/react'
import RoomTiers from '../components/RoomTiers.jsx'

const amenities = [
  ['Wi-Fi miễn phí', 'M2 8Q12 0 22 8M5 12Q12 6 19 12M8 16Q12 12 16 16M12 20v-1'],
  ['Bãi đỗ xe', 'M3 3h18v18H3zM10 17V7h3a3 3 0 0 1 0 6h-3'],
  ['Lễ tân 24/7', 'M2 20h20M3 16a9 9 0 0 1 18 0ZM12 7V4M10 4h4'],
  ['Điều hòa', 'M2 4h20v9H2zM5 10h14M7 16l-1 4M12 16v5M17 16l1 4'],
]

export default function HomePage() {
  const reduced = useReducedMotion()
  return (
    <div className="home">
      <section className="home-inner home-hero">
        <motion.div initial={reduced ? false : { opacity: 0, y: 12 }}
          animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.32, ease: 'easeOut' }}>
          <strong>TT HOTEL</strong>
          <h1>Trải nghiệm kỳ nghỉ theo cách của bạn.</h1>
          <p>Chọn phòng phù hợp cho chuyến đi của bạn.</p>
          <a className="home-action" href="#/hang-phong">Tìm phòng ngay <span aria-hidden="true">→</span></a>
        </motion.div>
        <div className="hotel-photo" role="img" aria-label="Minh họa phòng nghỉ với cửa sổ lớn nhìn ra thành phố" />
      </section>
      <RoomTiers featured />
      <section className="home-section">
        <div className="home-inner">
          <h2>Tiện nghi khách sạn</h2>
          <ul className="amenities">
            {amenities.map(([label, path]) => (
              <li key={label}>
                <svg width="28" height="28" viewBox="0 0 24 24" aria-hidden="true">
                  <path d={path} />
                </svg>
                {label}
              </li>
            ))}
          </ul>
        </div>
      </section>
      <section className="home-section">
        <div className="home-inner home-about">
          <div className="hotel-photo photo-2" />
          <div>
            <h2>Về TT Hotel</h2>
            <p>Bạn đi công tác, du lịch cùng gia đình hay chỉ muốn nghỉ ngơi cuối tuần? Hãy cho TT Hotel biết nhu cầu của bạn để được tư vấn chọn phòng.</p>
            <a href="#/lien-he">Liên hệ với chúng tôi <span aria-hidden="true">→</span></a>
          </div>
        </div>
      </section>
    </div>
  )
}
