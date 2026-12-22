using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class GeminiConnectionMenu
{
    private const string KeyFilePath = @"C:\Users\User\AppData\Local\PotionShop\GeminiApiKey.txt";
    private const string TestPrompt = "Ответь одним словом: OK";

    [MenuItem("Tools/Potion Shop/Test Gemini Connection")]
    private static async void TestGeminiConnection()
    {
        try
        {
            GeminiApiClient client = GeminiApiClient.FromLocalKeyFile(KeyFilePath);
            GeminiResult result = await client.GenerateAsync(TestPrompt);
            if (result.IsSuccess)
                Debug.Log("Gemini connection test: " + result.Text);
            else
                Debug.LogError("Gemini connection test failed: " + result.Error);
        }
        catch (Exception exception)
        {
            Debug.LogError("Gemini connection test failed: " + exception.Message);
        }
    }
}
