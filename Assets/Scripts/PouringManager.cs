using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class PouringManager : MonoBehaviour
{
    [Header("Settings")]
    public float moveSpeed = 8f;
    public float pourSpeed = 2.0f; // Tốc độ hoạt cảnh nước chảy
    public Vector3 pourOffset = new Vector3(-1f, 1.2f, 0f);

    private TestTubeController selectedTube;
    private bool isBusy = false;
    private TestTubeController[] allTubes; // Danh sách tất cả các bình trong scene
    private int filledBottlesGoal;         // Số lượng bình cần hoàn thành để thắng
    private bool gameEnded = false;

    [Header("UI Managers")]
    public GameObject winPanel;   // Kéo Panel Thắng vào đây
    public GameObject losePanel;  // Kéo Panel Thua vào đây

    
    private void Start()
    {
        Invoke("InitializeGame", 0.1f);
        
    }
    void Update()
    {
        if (isBusy || gameEnded) return; 

        if (Input.GetMouseButtonDown(0))
        {
            HandleClick();
        }
    }
    void InitializeGame()
    {
        allTubes = FindObjectsOfType<TestTubeController>();

        // Mục tiêu thắng thường bằng tổng số bình TRỪ ĐI số bình rỗng (ví dụ 6 - 2 = 4 màu)
        // Bạn có thể chỉnh lại số này theo ý muốn
        LevelGenerator generator = FindObjectOfType<LevelGenerator>();
        if (generator != null)
        {
            filledBottlesGoal = generator.totalBottles - generator.emptyBottles;
        }
    }
    void HandleClick()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction);

        if (hit.collider != null)
        {
            TestTubeController clickedTube = hit.collider.GetComponent<TestTubeController>();
            if (clickedTube == null) return;

            // --- CLICK LẦN 1: CHỌN BÌNH NGUỒN ---
            if (selectedTube == null)
            {
                if (clickedTube.IsBottleComplete())
                {
                    Debug.Log("Bình này đã xong, không thể chọn!");
                    return;
                }
                // Chỉ chọn nếu bình không rỗng
                if (clickedTube.GetTopColor() != Color.clear)
                {
                    selectedTube = clickedTube;
                    // Hiệu ứng nhấc bình nhẹ (Optional)
                    selectedTube.transform.position += Vector3.up * 0.2f;
                    Debug.Log("Đã chọn bình nguồn: " + selectedTube.name);
                }
            }
            // --- CLICK LẦN 2: CHỌN BÌNH ĐÍCH ---
            else
            {
                if (clickedTube != selectedTube)
                {
                    // Kiểm tra luật chơi
                    Color colorToPour = selectedTube.GetTopColor();

                    if (clickedTube.CanPourInto(colorToPour))
                    {
                        // Trả bình nguồn về vị trí cũ một chút để animation bắt đầu mượt
                        selectedTube.transform.position -= Vector3.up * 0.2f;
                        StartCoroutine(ProcessPouring(selectedTube, clickedTube));
                    }
                    else
                    {
                        Debug.Log("Không thể rót! Sai màu hoặc đầy.");
                        selectedTube.transform.position -= Vector3.up * 0.2f; // Hạ xuống
                        selectedTube = null;
                    }
                }
                else
                {
                    // Bỏ chọn
                    selectedTube.transform.position -= Vector3.up * 0.2f;
                    selectedTube = null;
                }
            }
        }
    }

    // Trong PouringManager.cs

    IEnumerator ProcessPouring(TestTubeController source, TestTubeController destination)
    {
        isBusy = true;

        // --- XÁC ĐỊNH HƯỚNG ---
        float directionMultiplier = (destination.transform.position.x < source.transform.position.x) ? 1.0f : -1.0f;

        int sourceLevelCount = source.GetCurrentLevelIndex() + 1;
        float targetAngleMagnitude = Mathf.Lerp(100f, 60f, (float)sourceLevelCount / source.colorLevels.Count);
        float tiltAngle = targetAngleMagnitude * directionMultiplier;

        // 1. Di chuyển
        Vector3 startPos = source.transform.position;
        Vector3 calculatedOffset = new Vector3(directionMultiplier * 1.0f, pourOffset.y, 0);
        Vector3 targetPos = destination.transform.position + calculatedOffset;

        yield return MoveTo(source.transform, targetPos);

        // 2. Nghiêng bình
        Quaternion startRot = source.transform.rotation;
        Quaternion tiltRot = Quaternion.Euler(0, 0, tiltAngle);

        float t = 0;
        while (t < 1)
        {
            t += Time.deltaTime * 5f;
            source.transform.rotation = Quaternion.Slerp(startRot, tiltRot, t);
            yield return null;
        }

        // 3. LOGIC RÓT
        bool keepPouring = true;
        while (keepPouring)
        {
            Color colorBeingPoured = source.GetTopColor();
            int sourceLevelIdx = source.GetCurrentLevelIndex();
            int destLevelIdx = destination.GetCurrentLevelIndex();
            int targetDestLevelIdx = destLevelIdx + 1;

            if (colorBeingPoured == Color.clear || targetDestLevelIdx >= destination.colorLevels.Count)
            {
                keepPouring = false;
                break;
            }

            destination.SetLevelColor(targetDestLevelIdx, colorBeingPoured);

            float sourceStartFill = source.GetMaxFillOfLevel(sourceLevelIdx);
            float sourceTargetFill = source.GetMaxFillOfLevel(sourceLevelIdx - 1);
            float destStartFill = destination.GetMaxFillOfLevel(destLevelIdx);
            float destTargetFill = destination.GetMaxFillOfLevel(targetDestLevelIdx);

            float animTime = 0;
            while (animTime < 1f)
            {
                animTime += Time.deltaTime * pourSpeed;

                // Tính toán mức nước hiện tại đang animation
                float currentSourceFill = Mathf.Lerp(sourceStartFill, sourceTargetFill, animTime);
                float currentDestFill = Mathf.Lerp(destStartFill, destTargetFill, animTime);

                source.SetFillAmountDirectly(currentSourceFill);
                destination.SetFillAmountDirectly(currentDestFill);

                // === [LOGIC MỚI: TÍNH ĐIỂM CHẠM DÒNG NƯỚC CHÍNH XÁC] ===
                // Lấy vị trí Y bề mặt nước của bình đích (đang dâng lên)
                float surfaceY = destination.GetWaterSurfaceY(currentDestFill);

                // Nếu bình đích đang quá cạn, ta có thể giới hạn cho dòng nước cắm sâu xuống một chút để đẹp hơn
                // Nhưng về cơ bản surfaceY sẽ trả về đúng vị trí đáy hoặc mặt nước

                // Cập nhật dòng nước chạm đúng vào surfaceY
                source.SetStreamState(true, directionMultiplier, colorBeingPoured, surfaceY);
                // ========================================================

                yield return null;
            }

            source.SetFillAmountDirectly(sourceTargetFill);
            destination.SetFillAmountDirectly(destTargetFill);

            // --- NGHIÊNG THÊM ---
            int newSourceCount = sourceLevelIdx;
            float newFillRatio = (float)newSourceCount / source.colorLevels.Count;
            float newTargetAngle = Mathf.Lerp(95f, 50f, newFillRatio);
            Quaternion newTiltRot = Quaternion.Euler(0, 0, newTargetAngle * directionMultiplier);

            // Cần lấy lại vị trí mặt nước cuối cùng sau khi rót xong tầng này
            float finalSurfaceY = destination.GetWaterSurfaceY(destTargetFill);

            float adjustTime = 0;
            Quaternion currentRot = source.transform.rotation;
            while (adjustTime < 1)
            {
                adjustTime += Time.deltaTime * 10f;
                source.transform.rotation = Quaternion.Slerp(currentRot, newTiltRot, adjustTime);

                // Vẫn giữ dòng nước chạm vào mặt nước (lúc này mặt nước đã đứng yên ở tầng mới)
                source.SetStreamState(true, directionMultiplier, colorBeingPoured, finalSurfaceY);
                yield return null;
            }

            Color nextColorInSource = source.GetTopColor();
            if (nextColorInSource == Color.clear ||
                !IsColorSame(nextColorInSource, colorBeingPoured) ||
                destination.GetCurrentLevelIndex() >= destination.colorLevels.Count - 1)
            {
                keepPouring = false;
            }
        }

        source.SetStreamState(false, directionMultiplier);
        if (destination.IsBottleComplete())
        {
            destination.LockBottle();
            
        }
        // 4. Kết thúc
        t = 0;
        Quaternion finalRot = source.transform.rotation;
        while (t < 1)
        {
            t += Time.deltaTime * 5f;
            source.transform.rotation = Quaternion.Slerp(finalRot, Quaternion.identity, t);
            yield return null;
        }

        yield return MoveTo(source.transform, startPos);
        selectedTube = null;
        isBusy = false;
        CheckWinCondition();

        // 2. Nếu chưa thắng thì mới kiểm tra xem có bị kẹt (thua) không
        if (!gameEnded)
        {
            CheckLossCondition();
        }
    }

    IEnumerator MoveTo(Transform obj, Vector3 target)
    {
        while (Vector3.Distance(obj.position, target) > 0.05f)
        {
            obj.position = Vector3.MoveTowards(obj.position, target, moveSpeed * Time.deltaTime);
            yield return null;
        }
        obj.position = target;
    }

    bool IsColorSame(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.05f && Mathf.Abs(a.g - b.g) < 0.05f && Mathf.Abs(a.b - b.b) < 0.05f;
    }
    void CheckWinCondition()
    {
        if (gameEnded) return;

        int completedCount = 0;
        foreach (var tube in allTubes)
        {
            if (tube.IsBottleComplete())
            {
                completedCount++;
            }
        }

        // Debug.Log("Số bình hoàn thành: " + completedCount + "/" + filledBottlesGoal);

        if (completedCount >= filledBottlesGoal)
        {
            gameEnded = true;
            
            Debug.Log("<color=green>VICTORY!</color>");

            // Hiện bảng thắng sau 0.5s để người chơi kịp nhìn hiệu ứng cuối cùng
            if (winPanel != null) Invoke("ShowWinPanel", 0.5f);
        }
    }

    // SỬA LẠI HÀM CheckLossCondition
    // Trong file PouringManager.cs

    void CheckLossCondition()
    {
        if (gameEnded) return;

        bool possibleMoveFound = false;

        foreach (var sourceTube in allTubes)
        {
            // 1. Bỏ qua bình Rỗng hoặc bình đã hoàn thành
            if (sourceTube.GetTopColor() == Color.clear || sourceTube.IsBottleComplete())
                continue;

            Color sourceColor = sourceTube.GetTopColor();

            foreach (var destTube in allTubes)
            {
                if (sourceTube == destTube) continue;

                // 2. Kiểm tra vật lý xem có rót được không
                if (destTube.CanPourInto(sourceColor))
                {
                    // === [LOGIC QUAN TRỌNG ĐỂ CHẶN LOOP 2 BÌNH] ===

                    // Nếu bình ĐÍCH là RỖNG
                    if (destTube.GetTopColor() == Color.clear)
                    {
                        // Và bình NGUỒN lại là "Thuần một màu" (Uniform)
                        // Ví dụ: Bình A có 2 ô Đỏ, Rót sang bình B rỗng -> Bình B có 2 ô Đỏ.
                        // -> Kết quả y hệt nhau, không mở ra nước đi mới. Đây là nước đi chết.
                        if (sourceTube.IsUniformColor())
                        {
                            // Bỏ qua, không tính đây là một nước đi cứu cánh
                            continue;
                        }
                    }

                    // Nếu vượt qua bộ lọc trên, tức là nước đi này có giá trị
                    possibleMoveFound = true;

                    // Mở dòng này nếu bạn muốn xem game đang nghĩ "còn đường" ở đâu:
                    Debug.Log($"Vẫn còn nước đi hợp lệ: {sourceTube.name} sang {destTube.name}");

                    break;
                }
            }
            if (possibleMoveFound) break;
        }

        if (!possibleMoveFound)
        {
            gameEnded = true;
            Debug.LogError("<color=red>GAME OVER! (Đã chặn trường hợp Ping-Pong 2 bình)</color>");
            if (losePanel != null) Invoke("ShowLosePanel", 0.5f);
        }
    }


    void ShowWinPanel()
    {
        if (winPanel != null) winPanel.SetActive(true);
    }

    void ShowLosePanel()
    {
        if (losePanel != null) losePanel.SetActive(true);
    }

    // Hàm này gắn vào nút "Replay" trên UI
    public void RestartLevel()
    {
        Debug.Log("ok");
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Hàm này gắn vào nút "Next Level" (Nếu bạn có nhiều Scene)
    public void NextLevel()
    {
        // Ví dụ: Load scene tiếp theo theo thứ tự Build Settings
        int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextSceneIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(nextSceneIndex);
        }
        else
        {
            Debug.Log("Đã hết màn chơi!");
            // Hoặc quay về Menu chính: SceneManager.LoadScene("MainMenu");
        }
    }
}