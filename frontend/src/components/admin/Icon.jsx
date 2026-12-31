const paths = {
  overview: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  customers: 'M16 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0M4 21v-2c0-6 16-6 16 0v2',
  staff: 'M13 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0M2 20v-1c0-6 14-6 14 0v1M16 4a4 4 0 0 1 0 8M18 15q4 1 4 5',
  system: 'M4 4h16v16H4zM8 8h8M8 12h8M8 16h4',
  business: 'M2 7h20v13H2zM8 7V4h8v3M2 12q10 4 20 0M12 13v3',
  settings: 'M3 6h4m4 0h10M3 18h10m4 0h4M11 6a2 2 0 1 1-4 0 2 2 0 1 1 4 0M17 18a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
  back: 'M4 12h16M10 6l-6 6 6 6',
  exit: 'M10 4H4v16h6M10 12h11m-5-5 5 5-5 5',
  collapse: 'M12 6l-6 6 6 6M19 6l-6 6 6 6',
  next: 'M9 6l6 6-6 6',
  refresh: 'M20 10a8 8 0 1 0-1 7M20 4v6h-6',
  search: 'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0M15 15l6 6',
  close: 'M6 6l12 12M18 6 6 18',
}
export default function Icon({ name }) {
  return (
    <svg width="18" height="18" viewBox="0 0 24 24" aria-hidden="true" fill="none"
      stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round">
      <path d={paths[name]} />
    </svg>
  )
}
