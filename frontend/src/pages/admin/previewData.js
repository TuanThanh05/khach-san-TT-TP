const names = [
  'Nguyễn Văn An', 'Trần Văn Bình', 'Lê Thị Chi', 'Phạm Minh Đức', 'Đỗ Thu Hà',
  'Lâm Gia Huy', 'Vũ Mai Lan', 'Lý Thanh Mai', 'Trương Bảo Nam', 'Trần Như Quỳnh',
  'Phan Ngọc Anh', 'Ngô Kim Ngân', 'Hoàng Văn Phúc', 'Bùi Hải Yến', 'Đinh Quang Minh',
  'Nguyễn Duy Khang', 'Đỗ Phương Linh', 'Lê Minh Tuấn', 'Phạm Hồng Nhung', 'Võ Thế Sơn',
  'Hồ Quang Dũng', 'Tạ Ngọc Ánh', 'Nguyễn Nhật Long', 'Lê Anh Thư',
]

export function normalize(value) {
  return value.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').replaceAll('đ', 'd')
}

export const customers = names.map((name, index) => {
  const username = normalize(name).replaceAll(' ', '')
  return {
    id: 101 + index,
    name, username,
    email: username + '@example.com',
    phone: '09•• ••• ' + (310 + index),
    created: String(28 - index).padStart(2, '0') + '/12/2026',
    verified: index !== 4,
    reason: [2, 7, 15].includes(index) ? 'Tạm khóa theo yêu cầu của khách hàng.' : '',
  }
})

export const staff = [
  ['Trần Minh Anh', 'Quản trị viên'], ['Bùi Đức Long', 'Quản lý'],
  ['Ngô Thanh Hà', 'Lễ tân'], ['Đinh Tú Anh', 'Lễ tân'], ['Trần Ngọc Lan', 'Buồng phòng'],
]

export const logs = [
  ['Quản trị viên', 'Thêm nhân viên', 'Thành công', '15:30'],
  ['Bùi Đức Long', 'Đăng nhập', 'Thành công', '15:25'],
  ['Nguyễn Văn An', 'Đăng nhập', 'Thất bại', '15:20'],
  ['Quản trị viên', 'Khóa tài khoản', 'Thành công', '15:15'],
  ['Quản trị viên', 'Cập nhật cài đặt', 'Thành công', '15:10'],
  ['Ngô Thanh Hà', 'Đăng nhập', 'Thành công', '14:50'],
]
