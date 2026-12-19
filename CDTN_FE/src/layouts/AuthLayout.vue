
<script setup lang="ts">
import { School, UserFilled, Lock } from '@element-plus/icons-vue'
</script>

<template>
  <div class="auth-layout">
    <!-- Animated background -->
    <div class="aurora-background" aria-hidden="true">
      <div class="aurora aurora--one"></div>
      <div class="aurora aurora--two"></div>
      <div class="aurora aurora--three"></div>
      <div class="noise-layer"></div>

      <div class="floating-orb orb--one"></div>
      <div class="floating-orb orb--two"></div>
      <div class="floating-orb orb--three"></div>

      <div class="grid-overlay"></div>
    </div>

    <!-- Left branding panel -->
    <aside class="auth-layout__brand">
      <div class="brand-inner">
        <div class="brand-logo">
          <el-icon><School /></el-icon>
        </div>

        <div class="brand-kicker">
          <span class="kicker-dot"></span>
          GRADUATION PROJECT MANAGEMENT
        </div>

        <h1>
          Quản lý chuyên đề
          <span>tốt nghiệp</span>
        </h1>

        <p class="brand-description">
          Nền tảng quản lý đăng ký chủ đề, tổ chức nhóm,
          phân công và theo dõi tiến độ thực hiện chuyên đề
          tốt nghiệp một cách khoa học, hiệu quả.
        </p>

        <div class="brand-divider"></div>

        <div class="brand-features">
          <div class="feature-item">
            <div class="feature-icon">
              <el-icon><School /></el-icon>
            </div>
            <div>
              <strong>Quản lý học thuật</strong>
              <span>Theo dõi đề tài và tiến độ</span>
            </div>
          </div>

          <div class="feature-item">
            <div class="feature-icon">
              <el-icon><UserFilled /></el-icon>
            </div>
            <div>
              <strong>Kết nối nhóm</strong>
              <span>Đăng ký và tổ chức thành viên</span>
            </div>
          </div>

          <div class="feature-item">
            <div class="feature-icon">
              <el-icon><Lock /></el-icon>
            </div>
            <div>
              <strong>Quản lý an toàn</strong>
              <span>Phân quyền và bảo mật tài khoản</span>
            </div>
          </div>
        </div>

        <div class="brand-footer">
          <span class="footer-line"></span>
          <span>HỆ THỐNG QUẢN LÝ CHUYÊN ĐỀ TỐT NGHIỆP</span>
        </div>
      </div>

      <!-- Decorative rings -->
      <div class="brand-decoration" aria-hidden="true">
        <div class="ring ring--one"></div>
        <div class="ring ring--two"></div>
        <div class="ring ring--three"></div>
        <div class="ring-center"></div>
      </div>
    </aside>

    <!-- Right login content -->
    <main class="auth-layout__content">
      <div class="content-glow content-glow--one"></div>
      <div class="content-glow content-glow--two"></div>

      <div class="auth-content-inner">
        <div class="mobile-brand">
          <el-icon><School /></el-icon>
          <span>CDTN</span>
        </div>

        <RouterView />
        
        <div class="content-footer">
          <span>© 2026 CDTN</span>
          <span class="footer-separator">•</span>
          <span>Hệ thống quản lý chuyên đề tốt nghiệp</span>
        </div>
      </div>
    </main>
  </div>
</template>

<style scoped>
.auth-layout {
  position: relative;
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  min-height: 100vh;
  overflow: hidden;
  isolation: isolate;
  background: #f7f8fc;
}
/* ================= BACKGROUND ================= */

.aurora-background {
  position: absolute;
  inset: 0 auto 0 0;
  width: 50%;
  z-index: 0;
  overflow: hidden;
  background: linear-gradient(
    135deg,
    #101b40 0%,
    #263d78 55%,
    #17264d 100%
  );
  pointer-events: none;
}

.aurora {
  position: absolute;
  width: 65%;
  height: 75%;
  border-radius: 50%;
  filter: blur(90px);
  opacity: 0.48;
  will-change: transform;
}

.aurora--one {
  top: -30%;
  left: -15%;
  background: #5579ed;
  animation: auroraOne 18s ease-in-out infinite alternate;
}

.aurora--two {
  right: -25%;
  bottom: -25%;
  background: #8656cb;
  animation: auroraTwo 22s ease-in-out infinite alternate;
}

.aurora--three {
  top: 35%;
  left: 25%;
  width: 45%;
  height: 45%;
  background: #16a9c5;
  opacity: 0.24;
  animation: auroraThree 16s ease-in-out infinite alternate;
}

@keyframes auroraOne {
  0% { transform: translate(0, 0) scale(1); }
  100% { transform: translate(15%, 25%) scale(1.25); }
}

@keyframes auroraTwo {
  0% { transform: translate(0, 0) scale(1); }
  100% { transform: translate(-20%, -15%) scale(1.3); }
}

@keyframes auroraThree {
  0% { transform: translate(0, 0); }
  100% { transform: translate(20%, -20%); }
}

.noise-layer {
  position: absolute;
  inset: 0;
  opacity: 0.08;
  background-image: url("data:image/svg+xml,%3Csvg viewBox='0 0 180 180' xmlns='http://www.w3.org/2000/svg'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='3' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)' opacity='.3'/%3E%3C/svg%3E");
}

.grid-overlay {
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(rgba(255,255,255,.035) 1px, transparent 1px),
    linear-gradient(90deg, rgba(255,255,255,.035) 1px, transparent 1px);
  background-size: 48px 48px;
  mask-image: linear-gradient(to right, black, transparent);
}

.floating-orb {
  position: absolute;
  border: 1px solid rgba(255,255,255,.18);
  border-radius: 50%;
  box-shadow: inset 0 0 35px rgba(255,255,255,.06);
  animation: floatOrb 12s ease-in-out infinite alternate;
}

.orb--one {
  width: 110px;
  height: 110px;
  top: 12%;
  left: 10%;
}

.orb--two {
  width: 48px;
  height: 48px;
  top: 70%;
  left: 43%;
  animation-delay: -4s;
}

.orb--three {
  width: 75px;
  height: 75px;
  bottom: 9%;
  left: 12%;
  animation-delay: -7s;
}

@keyframes floatOrb {
  from { transform: translateY(0) rotate(0deg); }
  to { transform: translateY(-25px) rotate(25deg); }
}

/* ================= BRAND PANEL ================= */

.auth-layout__brand {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 64px clamp(40px, 8vw, 120px);
  color: #fff;
  overflow: hidden;
}

.brand-inner {
  position: relative;
  z-index: 2;
  width: 100%;
  max-width: 480px;
}

.brand-logo {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 66px;
  height: 66px;
  margin-bottom: 40px;
  border: 1px solid rgba(255,255,255,.3);
  border-radius: 20px;
  background: rgba(255,255,255,.12);
  backdrop-filter: blur(15px);
  box-shadow: 0 12px 40px rgba(0,0,0,.15);
}

.brand-logo .el-icon {
  font-size: 34px;
}

.brand-kicker {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 20px;
  color: #b8d8ff;
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 2.2px;
}

.kicker-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #69e6c2;
  box-shadow: 0 0 14px #69e6c2;
  animation: pulse 2s infinite;
}

@keyframes pulse {
  50% { opacity: .4; transform: scale(.75); }
}

.brand-inner h1 {
  margin: 0;
  color: #fff;
  font-size: clamp(34px, 3.5vw, 54px);
  line-height: 1.18;
  font-weight: 800;
  letter-spacing: -1.8px;
}

.brand-inner h1 span {
  display: block;
  color: #a9caff;
}

.brand-description {
  max-width: 420px;
  margin: 25px 0 30px;
  color: rgba(255,255,255,.78);
  font-size: 15px;
  line-height: 1.9;
}

.brand-divider {
  width: 70px;
  height: 3px;
  margin: 32px 0;
  border-radius: 10px;
  background: linear-gradient(90deg, #7be4d0, transparent);
}

.brand-features {
  display: flex;
  flex-direction: column;
  gap: 23px;
}

.feature-item {
  display: flex;
  align-items: center;
  gap: 15px;
}

.feature-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 42px;
  height: 42px;
  flex-shrink: 0;
  border: 1px solid rgba(255,255,255,.18);
  border-radius: 13px;
  background: rgba(255,255,255,.1);
}

.feature-icon .el-icon {
  font-size: 20px;
  color: #a9e9ff;
}

.feature-item strong,
.feature-item span {
  display: block;
}

.feature-item strong {
  margin-bottom: 4px;
  color: #fff;
  font-size: 13px;
}

.feature-item span {
  color: rgba(255,255,255,.62);
  font-size: 12px;
}

.brand-footer {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-top: 65px;
  color: rgba(255,255,255,.52);
  font-size: 9px;
  letter-spacing: 1.5px;
}

.footer-line {
  width: 25px;
  height: 1px;
  background: rgba(255,255,255,.5);
}

/* Decorative rings */

.brand-decoration {
  position: absolute;
  width: 450px;
  height: 450px;
  right: -240px;
  bottom: -170px;
  opacity: .5;
}

.ring {
  position: absolute;
  inset: 0;
  border: 1px solid rgba(255,255,255,.2);
  border-radius: 50%;
}

.ring--two {
  inset: 35px;
}

.ring--three {
  inset: 70px;
}

.ring-center {
  position: absolute;
  top: 50%;
  left: 50%;
  width: 12px;
  height: 12px;
  border-radius: 50%;
  background: #9bd8ff;
  box-shadow: 0 0 35px 12px rgba(91,183,255,.4);
}

/* ================= CONTENT PANEL ================= */

.auth-layout__content {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  min-width: 0;
  padding: 50px clamp(24px, 6vw, 90px);
  background:
    radial-gradient(ellipse at 100% 0%, rgba(143,166,255,.14), transparent 40%),
    radial-gradient(ellipse at 0% 100%, rgba(113,203,220,.10), transparent 40%),
    #f7f8fc;
  overflow: hidden;
}

.content-glow {
  position: absolute;
  width: 350px;
  height: 350px;
  border-radius: 50%;
  filter: blur(90px);
  pointer-events: none;
}

.content-glow--one {
  top: -200px;
  right: -100px;
  background: rgba(120,141,240,.18);
  animation: glowMove 15s infinite alternate;
}

.content-glow--two {
  bottom: -230px;
  left: -100px;
  background: rgba(66,187,190,.13);
  animation: glowMove 18s infinite alternate-reverse;
}

@keyframes glowMove {
  to { transform: translate(45px, 50px) scale(1.2); }
}

.auth-content-inner {
  position: relative;
  z-index: 2;
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  max-width: 480px;
}

.mobile-brand {
  display: none;
}

.content-footer {
  display: flex;
  justify-content: center;
  flex-wrap: wrap;
  gap: 9px;
  margin-top: 38px;
  color: #a0a8ba;
  font-size: 11px;
  text-align: center;
}

.footer-separator {
  color: #c0c6d4;
}

@media (max-width: 900px) {
  .auth-layout {
    grid-template-columns: 1fr;
  }
.aurora-background {
    display: none;
  }
  .auth-layout__brand {
    display: none;
  }

  .auth-layout__content {
    min-height: 100vh;
    padding: 35px 20px;
  }

  .mobile-brand {
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 35px;
    color: #344c80;
    font-size: 21px;
    font-weight: 800;
  }

  .mobile-brand .el-icon {
    font-size: 29px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .aurora,
  .floating-orb,
  .kicker-dot,
  .content-glow {
    animation: none !important;
  }
}
</style>
