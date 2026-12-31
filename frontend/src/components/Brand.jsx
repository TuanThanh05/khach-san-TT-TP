export default function Brand({ hotelName = 'TT Hotel' }) {
  return (
    <a className="brand" href="#/">
      <svg width="36" height="36" viewBox="0 0 36 36" fill="currentColor" aria-hidden="true">
        <path d="M1 22 9 17v15H1zM12 13l9-5v24h-9zM24 3l11 6v23H24z" />
      </svg>
      <span>{hotelName}</span>
    </a>
  )
}
