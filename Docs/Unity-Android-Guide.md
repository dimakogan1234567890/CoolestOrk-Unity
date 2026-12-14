# Сборка Android

## Конфигурация

| Параметр | Значение |
| --- | --- |
| Unity | `6000.3.22f1` |
| Модули | Android Build Support, Android SDK & NDK Tools, OpenJDK |
| Минимальная версия Android | 8.0 (API 26) |
| Архитектура | ARM64, IL2CPP |
| Идентификатор приложения | `com.dmitrykogan.coolestorc` |
| Ориентация | Горизонтальная |
| Сцена | `Assets/Scenes/Main.unity` |

## Сборка в редакторе

Путь к проекту должен содержать только символы ASCII.

Команда **Orcs → 3. Build development APK** применяет настройки Android, выбирает стартовую сцену и создаёт отладочную сборку в `Builds/Android/CoolestOrc-dev.apk`.

## Сборка из PowerShell

Скрипт запускается из корня проекта при закрытом редакторе.

```powershell
.\Tools\Build-Android.ps1 -UnityEditor "C:\Program Files\Unity\Hub\Editor\6000.3.22f1\Editor\Unity.exe"
```

Журнал сборки сохраняется в `Builds/android-build.log`.
