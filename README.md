# Material Controller

Unity 6.3용 UPM 패키지입니다. Git URL로 설치하려면 Package Manager의 Install package from git URL에 `https://github.com/Figix/unity-material-controller.git#v0.1.0`을 입력합니다. Package Manager에서 Install package from tarball을 선택하고 배포용 tgz를 엽니다. 소스 설치 시 Install package from disk에서 package.json을 선택합니다.

Renderer 또는 그 부모에 MaterialController를 추가하고 Refresh로 슬롯을 찾습니다. Control을 켜고 인스펙터에서 값을 조절합니다. 런타임에는 SetColor, SetFloat 등으로 값을 변경할 수 있습니다.

빌드 시 고정할 슬롯만 Bake On Build를 선택합니다. 빌드 처리기는 빌드 대상 씬의 복사본에서 값을 머티리얼에 적용하고, 같은 씬 안의 동일한 원본과 값 조합을 재사용합니다. 모든 제어 슬롯이 고정되면 컨트롤러를 비활성화합니다. 실행 중 갱신하거나 실행 중 생성할 프리팹은 동적 상태로 사용하세요. 프리팹 미리보기에는 임포트 시 생성한 머티리얼을 사용합니다.

Package Manager의 Samples에서 Two Platforms를 Import하고 Platforms 씬을 여세요. Built-in Render Pipeline의 예제 전용 Sample Tint 셰이더를 사용합니다. 왼쪽 초록 발판은 빌드 시 고정되며 오른쪽 발판은 플레이 중 파랑과 자홍 사이를 왕복합니다. 두 발판의 공통 원본은 Platform.mat입니다.

게임별 연동은 Editor 어셈블리에서 MaterialControllerIntegration에 등록합니다. Prepare는 씬별 최종값 계산, Dynamic은 고정에서 제외할 슬롯 판정, FullyBaked는 연동 컴포넌트 정리, FloatDrawer는 셰이더별 인스펙터 확장에 사용합니다.


