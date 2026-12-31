import { useEffect, useState } from 'react'
import { getJson } from '../services/api.js'

const samples = [
  { id: 1, name: 'Standard', capacity: 2, area: 20 },
  { id: 2, name: 'Deluxe', capacity: 2, area: 28 },
  { id: 3, name: 'Suite', capacity: 4, area: 45 },
]

export default function RoomTiers({ featured = false }) {
  const [rooms, setRooms] = useState(null)
  const [failed, setFailed] = useState(false)
  const Title = featured ? 'h2' : 'h1'

  useEffect(() => {
    const controller = new AbortController()
    getJson('/room-tiers', controller.signal)
      .then(data => {
        if (!Array.isArray(data)) throw new Error('Invalid room tiers')
        setRooms(data)
      })
      .catch(() => {
        if (controller.signal.aborted) return
        setFailed(true)
        setRooms([])
      })
    return () => controller.abort()
  }, [])

  const preview = import.meta.env.DEV && rooms?.length === 0
  const list = preview ? samples : rooms
  return (
    <section className="home-section">
      <div className="home-inner">
        <div className="room-heading">
          <Title>{featured ? 'Hạng phòng nổi bật' : 'Hạng phòng'}</Title>
          {featured && <a href="#/hang-phong">Xem tất cả <span aria-hidden="true">→</span></a>}
        </div>
        {!list && <p role="status">Đang tải hạng phòng…</p>}
        {list?.length === 0 && <p>{failed ? 'Chưa tải được hạng phòng. Vui lòng thử lại sau.' : 'Hạng phòng đang được cập nhật.'}</p>}
        {list?.length > 0 && (
          <>
            <div className="room-grid">
              {(featured ? list.slice(0, 3) : list).map((room, index) => (
                <article key={room.id}>
                  <div className="room-frame">
                    <div className={`hotel-photo photo-${index % 3}`} />
                  </div>
                  <h3>{room.name}</h3>
                  <p>{room.capacity} khách · {room.area} m²{room.bedType && ` · ${room.bedType}`}</p>
                  {(!featured || list.length === 1) && room.description && <p>{room.description}</p>}
                </article>
              ))}
            </div>
            <small>{preview ? 'Hạng phòng và hình ảnh minh họa.' : 'Hình ảnh minh họa.'}</small>
          </>
        )}
      </div>
    </section>
  )
}
