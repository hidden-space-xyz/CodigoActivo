<script setup lang="ts">
import { certificateKey, useAccountCertificates } from '../model/use-account-certificates'
import type { CertificateFormat } from '../model/use-account-certificates'
import CertificatePreviewDialog from './CertificatePreviewDialog.vue'
import type { AccountCertificate } from '@/entities/account'
import { fullName } from '@/entities/user'
import { formatDateRange } from '@/shared/lib/date'
import { useCrudFeedback } from '@/shared/lib/feedback'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandButton } from '@/shared/ui/brand-button'

const feedback = useCrudFeedback()
const { certificates, entries, preview, isBusy, open, close, download } = useAccountCertificates()

async function onDownload(
  certificate: AccountCertificate,
  format: CertificateFormat,
): Promise<void> {
  try {
    await download(certificate, format)
  } catch (error) {
    feedback.error(error)
  }
}
</script>

<template>
  <section class="acc-pane" data-testid="certificates-section">
    <div class="acc-pane__head">
      <p class="acc-pane__lead">{{ $t('pages.account.certificates.lead') }}</p>
    </div>

    <p v-if="certificates.isLoading.value" class="acc-pane__state">{{ $t('common.loading') }}</p>
    <p v-else-if="certificates.isError.value" class="acc-pane__state">
      {{ $t('pages.account.certificates.error') }}
    </p>
    <p v-else-if="entries.length === 0" class="acc-pane__state" data-testid="certificates-empty">
      {{ $t('pages.account.certificates.empty') }}
    </p>

    <ul v-else class="cert-grid">
      <li
        v-for="certificate in entries"
        :key="certificateKey(certificate)"
        class="cert-tile"
        data-testid="certificate-tile"
      >
        <button
          type="button"
          class="cert-tile__open"
          data-testid="certificate-tile-open"
          :aria-label="
            $t('pages.account.certificates.openAria', {
              name: fullName(certificate),
              event: certificate.eventTitle,
            })
          "
          @click="open(certificate)"
        >
          <span class="cert-tile__paper" aria-hidden="true">
            <svg class="cert-tile__trail" viewBox="0 0 2400 50" focusable="false">
              <line class="cert-tile__streak--lime" x1="90" y1="7" x2="2400" y2="7" />
              <line class="cert-tile__streak--orange" x1="5" y1="25" x2="2400" y2="25" />
              <line class="cert-tile__streak--navy" x1="45" y1="43" x2="95" y2="43" />
              <line class="cert-tile__streak--azure" x1="125" y1="43" x2="2400" y2="43" />
            </svg>
          </span>

          <span class="cert-tile__body">
            <span class="cert-tile__name">{{ fullName(certificate) }}</span>
            <span class="cert-tile__event">{{ certificate.eventTitle }}</span>
            <span class="cert-tile__date">{{
              formatDateRange(certificate.startsAt, certificate.endsAt)
            }}</span>
            <span class="cert-tile__code">{{ certificate.code }}</span>
          </span>
        </button>

        <div class="cert-tile__actions">
          <BrandButton variant="ghost" @click="open(certificate)">
            {{ $t('pages.account.certificates.view') }}
          </BrandButton>
          <span class="cert-tile__formats">
            <BrandButton
              variant="link"
              :loading="isBusy(certificate, 'png')"
              @click="onDownload(certificate, 'png')"
            >
              <AppIcon v-if="!isBusy(certificate, 'png')" name="download" />
              <span>{{ $t('pages.account.certificates.png') }}</span>
            </BrandButton>
            <BrandButton
              variant="link"
              :loading="isBusy(certificate, 'pdf')"
              @click="onDownload(certificate, 'pdf')"
            >
              <AppIcon v-if="!isBusy(certificate, 'pdf')" name="download" />
              <span>{{ $t('pages.account.certificates.pdf') }}</span>
            </BrandButton>
          </span>
        </div>
      </li>
    </ul>

    <CertificatePreviewDialog
      :certificate="preview"
      :busy-png="isBusy(preview, 'png')"
      :busy-pdf="isBusy(preview, 'pdf')"
      @download="onDownload"
      @close="close"
    />
  </section>
</template>

<style scoped>
.acc-pane__head {
  margin-bottom: 18px;
}

.acc-pane__lead {
  font-size: 14px;
  line-height: 1.5;
  color: var(--ca-text-muted);
  max-width: 62ch;
}

.cert-grid {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
  gap: 14px;
}

.cert-tile {
  display: flex;
  flex-direction: column;
  border: 1px solid var(--ca-border-soft);
  border-radius: var(--ca-radius-md);
  background: var(--ca-surface);
  overflow: hidden;
  transition:
    border-color 0.18s ease,
    transform 0.18s ease;
}

.cert-tile:hover {
  border-color: var(--ca-primary);
  transform: translateY(-2px);
}

.cert-tile__open {
  display: flex;
  flex-direction: column;
  gap: 12px;
  flex: 1;
  padding: 0;
  border: none;
  background: none;
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.cert-tile__paper {
  position: relative;
  display: block;
  height: 76px;
  overflow: hidden;
  background: var(--ca-paper);
  border-bottom: 1px solid var(--ca-border-soft);
}

.cert-tile__trail {
  position: absolute;
  top: 50%;
  left: 16px;
  width: 24em;
  max-width: none;
  height: 0.5em;
  font-size: 52px;
  transform: translateY(-50%);
  fill: none;
  stroke-width: 10;
  stroke-linecap: round;
}

.cert-tile__streak--lime {
  stroke: var(--ca-certificate-lime);
}

.cert-tile__streak--orange {
  stroke: var(--ca-certificate-orange);
}

.cert-tile__streak--navy {
  stroke: var(--ca-certificate-navy);
}

.cert-tile__streak--azure {
  stroke: var(--ca-certificate-azure);
}

.cert-tile__body {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 12px 16px 0;
}

.cert-tile__name {
  font-family: var(--ca-font-display);
  font-weight: 700;
  font-size: 17px;
  line-height: 1.2;
  color: var(--ca-text-bright);
}

.cert-tile__event {
  font-size: 14px;
  line-height: 1.35;
  color: var(--ca-text);
}

.cert-tile__date {
  font-size: 13px;
  color: var(--ca-text-muted);
}

.cert-tile__code {
  margin-top: 2px;
  font-family: var(--ca-font-mono);
  font-size: 11px;
  letter-spacing: 0.06em;
  color: var(--ca-text-faint);
}

.cert-tile__actions {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  flex-wrap: wrap;
  padding: 14px 16px 16px;
}

.cert-tile__formats {
  display: inline-flex;
  align-items: center;
  gap: 10px;
}

@media (max-width: 640px) {
  .cert-grid {
    grid-template-columns: 1fr;
  }
}
</style>
