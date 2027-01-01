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
  const userName = normalize(name).replaceAll(' ', '')
  return {
    id: 101 + index,
    name, userName,
    email: userName + '@example.com',
    phone: '09•• ••• ' + (310 + index),
    createdAt: String(28 - index).padStart(2, '0') + '/12/2026',
    reason: [2, 7, 15].includes(index) ? 'Tạm khóa theo yêu cầu của khách hàng.' : '',
  }
})

export const staff = [
  'Trần Minh Anh', 'Bùi Đức Long', 'Ngô Thanh Hà', 'Đinh Tú Anh', 'Trần Ngọc Lan',
  'Trần Nam Khánh', 'Lê Bảo Trân', 'Vũ Thị Hà', 'Bùi Hải Vân', 'Đỗ Ánh Dương',
  'Lê Thu Thảo', 'Phan Văn Linh', 'Tạ Ngọc Châu',
].map((fullName, index) => ({
  id: index + 1, fullName,
  email: normalize(fullName).replaceAll(' ', '') + '@example.com',
  phone: '09000000' + String(index + 1).padStart(2, '0'),
  role: ['Admin', 'Manager', 'Receptionist', 'Receptionist', 'Housekeeper',
    'Receptionist', 'Receptionist', 'Receptionist'][index] ?? 'Housekeeper',
  isLocked: index === 4,
  lockReason: index === 4 ? 'Tạm khóa trong thời gian nhân viên nghỉ dài hạn.' : null,
}))

export const logs = [
  ['Quản trị viên', 'Thêm nhân viên', 'Thành công', '15:30'],
  ['Bùi Đức Long', 'Đăng nhập', 'Thành công', '15:25'],
  ['Nguyễn Văn An', 'Đăng nhập', 'Thất bại', '15:20'],
  ['Quản trị viên', 'Khóa tài khoản', 'Thành công', '15:15'],
  ['Quản trị viên', 'Cập nhật cài đặt', 'Thành công', '15:10'],
  ['Ngô Thanh Hà', 'Đăng nhập', 'Thành công', '14:50'],
]
