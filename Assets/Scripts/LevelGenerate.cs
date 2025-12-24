using UnityEngine;
using System.Collections.Generic;

public class LevelGenerator : MonoBehaviour
{
    public GameObject tubePrefab;
    public Transform[] spawnPositions;
    public Color[] availableColors;

    [Header("Config")]
    public int totalBottles = 8;
    public int emptyBottles = 2;
    public int levelsPerBottle = 4;

    private List<TestTubeController> spawnedTubes = new List<TestTubeController>();

    void Start()
    {
        GenerateLevel();
    }

    public void GenerateLevel()
    {
        int filledBottles = totalBottles - emptyBottles;
        List<Color> colorPool = new List<Color>();

        // Lấy danh sách màu dựa trên số lượng bình đầy
        List<Color> selectedColors = new List<Color>();
        List<Color> tempPool = new List<Color>(availableColors);

        for (int i = 0; i < filledBottles; i++)
        {
            if (tempPool.Count == 0) tempPool = new List<Color>(availableColors); // Tái sử dụng màu nếu thiếu
            int randomIndex = Random.Range(0, tempPool.Count);
            selectedColors.Add(tempPool[randomIndex]);
            tempPool.RemoveAt(randomIndex);
        }

        // Tạo bể màu (Mỗi màu có 4 đơn vị cho 4 tầng)
        foreach (Color c in selectedColors)
        {
            for (int j = 0; j < levelsPerBottle; j++)
            {
                colorPool.Add(c);
            }
        }

        // Xáo trộn màu
        ShuffleList(colorPool);

        // --- CẬP NHẬT CÁC MỐC NƯỚC CỦA BẠN ---
        // Tầng 1: -0.289, Tầng 2: -0.08, Tầng 3: 0.131, Tầng 4: 0.37
        float[] standardMaxFills = { -0.35f, -0.15f, 0.08f, 0.38f };

        for (int i = 0; i < totalBottles; i++)
        {
            GameObject newTube = Instantiate(tubePrefab, spawnPositions[i].position, Quaternion.identity);
            TestTubeController controller = newTube.GetComponent<TestTubeController>();

            controller.colorLevels = new List<TestTubeController.LiquidLevel>();

            if (i < filledBottles)
            {
                // BÌNH CÓ NƯỚC
                for (int j = 0; j < levelsPerBottle; j++)
                {
                    TestTubeController.LiquidLevel lv;
                    lv.name = "Level " + (j + 1);
                    lv.color = colorPool[0];
                    lv.maxFill = standardMaxFills[j];
                    controller.colorLevels.Add(lv);
                    colorPool.RemoveAt(0);
                }

                // Sau khi gán xong List màu, cập nhật shader và mức nước đầy
                controller.UpdateShaderColors();
                controller.SetFillAmountDirectly(0.37f); // Mức nước ở tầng 4 (0.37)
            }
            else
            {
                // BÌNH RỖNG
                for (int j = 0; j < levelsPerBottle; j++)
                {
                    TestTubeController.LiquidLevel lv;
                    lv.name = "Level " + (j + 1);
                    lv.color = Color.white;
                    lv.maxFill = standardMaxFills[j];
                    controller.colorLevels.Add(lv);
                }

                controller.UpdateShaderColors();
                controller.SetFillAmountDirectly(-0.6f); // Đáy bình là -0.6
            }

            spawnedTubes.Add(controller);
        }
    }

    void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            T temp = list[i];
            int randomIndex = Random.Range(i, list.Count);
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }
}