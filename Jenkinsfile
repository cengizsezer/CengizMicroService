pipeline {
  agent any
  options { timestamps() }
  triggers { githubPush() }

  environment {
    COMPOSE_FILES = "-f docker-compose.yml -f docker-compose.override.yml"
  }

  stages {
    stage('Prepare secrets & .env') {
      steps {
        withCredentials([
          file(credentialsId: 'google-vision-json', variable: 'VISIONFILE'),
          string(credentialsId: 'openai-api-key',  variable: 'OPENAI_KEY'),
          string(credentialsId: 'jwt-signing-key',   variable: 'JWT_KEY'),
          string(credentialsId: 'mssql-sa-password', variable: 'SA_PW')
        ]) {
          sh '''
            set +x   # Jenkins kabuğu -x ile açılır; sır taşıyan adımda komutlar loga yazılmasın
            set -eu
            LC_ALL=C

            # Çalışan site kapatılmadan önce denetlenir. Yalnız harf, rakam, - ve _ : diğer karakterler
            # .env ve bağlantı dizesinde farklı okunabilir.
            denetle() {
              case "$2" in
                '') echo "HATA: Jenkins'te $1 boş."; exit 1 ;;
                *[!A-Za-z0-9_-]*) echo "HATA: $1 yalnız harf, rakam, - ve _ içerebilir."; exit 1 ;;
              esac
              [ "${#2}" -ge "$3" ] || { echo "HATA: $1 en az $3 karakter olmalı."; exit 1; }
            }
            denetle jwt-signing-key "$JWT_KEY" 32
            denetle mssql-sa-password "$SA_PW" 16

            # Vision key'i workspace altına koy (repo ile birlikte mount edeceğiz)
            mkdir -p Services/OCRService/OCRService.Api/Config
            cp "$VISIONFILE" Services/OCRService/OCRService.Api/Config/vision-sa.json

            # .env dosyasını üret (sadece CI/Sunucu için)
            umask 077
            rm -f .env
            cat > .env <<EOF
ASPNETCORE_ENVIRONMENT=Production
OPENAI_API_KEY=${OPENAI_KEY}
JWT_SIGNING_KEY=${JWT_KEY}
SA_PASSWORD=${SA_PW}
GOOGLE_APPLICATION_CREDENTIALS=/app/Services/OCRService/OCRService.Api/Config/vision-sa.json
EOF

            echo ".env yazıldı (değerler loga yazılmaz)"
          '''
        }
      }
    }

    // İsteğe bağlı: tanımlı değilse yayın sürer, bordro parametre ekranı kilitli kalır.
    stage('Bordro kilidi ayarları') {
      steps {
        script {
          def ayarlar = ['bordro-cengiz-ozeti': 'BORDRO_CENGIZ_OZETI', 'bordro-mudur-ozeti': 'BORDRO_MUDUR_OZETI']
          for (kimlik in ['bordro-cengiz-ozeti', 'bordro-mudur-ozeti']) {
            try {
              withCredentials([string(credentialsId: kimlik, variable: 'OZET')]) {
                withEnv(["AYAR=${ayarlar[kimlik]}", "KIMLIK=${kimlik}"]) {
                  sh '''
                    set +x
                    set -eu
                    LC_ALL=C
                    case "$OZET" in
                      *[!A-Za-z0-9-]*) echo "UYARI: $KIMLIK beklenen biçimde değil, atlandı." ;;
                      v1-*) printf '%s=%s\\n' "$AYAR" "$OZET" >> .env; echo "$AYAR yazıldı (değer loga yazılmaz)" ;;
                      *) echo "UYARI: $KIMLIK bir şifre özeti değil (v1-... olmalı), atlandı." ;;
                    esac
                  '''
                }
              }
            } catch (Exception e) {
              echo "${kimlik} Jenkins'te yok ya da okunamadı; bu kişi için bordro parametre ekranı kilitli kalır."
            }
          }
        }
      }
    }

    stage('Build & Run Services') {
      steps {
        sh '''
          set -eux
          # Önce derle: hata verirse adım burada durur, çalışan site açık kalır.
          docker-compose ${COMPOSE_FILES} build
          docker-compose ${COMPOSE_FILES} down || true
          docker-compose ${COMPOSE_FILES} up -d
        '''
      }
    }

    stage('Seed Database') {
      steps {
        sh '''
          set -eux
          docker-compose ${COMPOSE_FILES} run --rm catalogseeder.api
        '''
      }
    }
  }

  post {
    always {
      sh 'docker-compose ${COMPOSE_FILES} ps || true'
    }
  }
}
